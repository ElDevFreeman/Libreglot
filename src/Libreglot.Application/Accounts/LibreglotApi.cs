using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Libreglot.Application.Api;
using Libreglot.Application.Sync;

namespace Libreglot.Application.Accounts;

/// <summary>The signed-in account as the device remembers it, so it still knows who it is offline.</summary>
public sealed record StoredAccount(string Id, string Email, string AccessToken, string RefreshToken, DateTime ExpiresAtUtc);

/// <summary>Keeps the account's tokens somewhere private to the app (secure storage, the browser's storage).</summary>
public interface ITokenStore
{
    Task<StoredAccount?> GetAsync();
    Task SetAsync(StoredAccount? account);
}

/// <summary>The API rejected the account's tokens (expired refresh token, deleted account): it has to sign in again.</summary>
public sealed class SignedOutException() : Exception("The account has to sign in again.");

/// <summary>Problem the API reported, as a code the UI turns into a message (see <c>AccountErrors</c>).</summary>
public sealed class ApiException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

/// <summary>
/// HTTP client of Libreglot.Api. Calls that need the account attach its bearer token and renew it (refresh token)
/// when it has expired.
/// </summary>
public sealed class LibreglotApi(HttpClient http, ITokenStore tokens, TimeProvider time)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _refresh = new(1, 1);

    /// <summary>Whether this build has a server to talk to. Without one the app is offline-only.</summary>
    public bool Configured => http.BaseAddress is not null;

    public Uri? BaseAddress => http.BaseAddress;

    public async Task<ProvidersResponse> GetProvidersAsync(CancellationToken ct = default) =>
        await http.GetFromJsonAsync<ProvidersResponse>("account/providers", Json, ct) ?? new ProvidersResponse(false);

    /// <summary>Where the browser starts the Google sign-in; the API sends it back to <paramref name="returnUrl"/>.</summary>
    public Uri GoogleSignInUri(string returnUrl) =>
        new(http.BaseAddress!, "account/google?returnUrl=" + Uri.EscapeDataString(returnUrl));

    public async Task RegisterAsync(string email, string password, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("account/register", new LoginRequest(email, password), Json, ct);
        if (!response.IsSuccessStatusCode) throw await ProblemAsync(response, ct);
    }

    public async Task<StoredAccount> LoginAsync(string email, string password, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("account/login", new LoginRequest(email, password), Json, ct);
        return await SignedInAsync(response, ct);
    }

    public async Task<StoredAccount> ExchangeGoogleCodeAsync(string code, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("account/google/token", new GoogleCodeRequest(code), Json, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized) throw new ApiException("external");
        return await SignedInAsync(response, ct);
    }

    public async Task<SyncResponse> SyncAsync(SyncRequest request, CancellationToken ct = default)
    {
        using var response = await SendAuthorizedAsync(() => new HttpRequestMessage(HttpMethod.Post, "sync")
        {
            Content = JsonContent.Create(request, options: Json)
        }, ct);
        if (!response.IsSuccessStatusCode) throw await ProblemAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<SyncResponse>(Json, ct) ?? throw new ApiException("server");
    }

    /// <summary>Deletes the account and everything the server keeps for it.</summary>
    public async Task DeleteAccountAsync(CancellationToken ct = default)
    {
        using var response = await SendAuthorizedAsync(() => new HttpRequestMessage(HttpMethod.Delete, "account"), ct);
        if (!response.IsSuccessStatusCode) throw await ProblemAsync(response, ct);
        await tokens.SetAsync(null);
    }

    private async Task<StoredAccount> SignedInAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode) throw await ProblemAsync(response, ct);
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(Json, ct) ?? throw new ApiException("server");

        using var me = new HttpRequestMessage(HttpMethod.Get, "account/me");
        me.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var meResponse = await http.SendAsync(me, ct);
        if (!meResponse.IsSuccessStatusCode) throw await ProblemAsync(meResponse, ct);
        var account = await meResponse.Content.ReadFromJsonAsync<MeResponse>(Json, ct) ?? throw new ApiException("server");

        var stored = new StoredAccount(account.Id, account.Email, token.AccessToken, token.RefreshToken, ExpiresAt(token));
        await tokens.SetAsync(stored);
        return stored;
    }

    private async Task<HttpResponseMessage> SendAuthorizedAsync(Func<HttpRequestMessage> request, CancellationToken ct)
    {
        var account = await tokens.GetAsync() ?? throw new SignedOutException();
        if (account.ExpiresAtUtc <= time.GetUtcNow().UtcDateTime) account = await RefreshAsync(account, ct);

        var response = await SendAsync(request(), account, ct);
        if (response.StatusCode != HttpStatusCode.Unauthorized) return response;

        response.Dispose();
        account = await RefreshAsync(account, ct);
        return await SendAsync(request(), account, ct);
    }

    private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, StoredAccount account, CancellationToken ct)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", account.AccessToken);
        return http.SendAsync(request, ct);
    }

    private async Task<StoredAccount> RefreshAsync(StoredAccount used, CancellationToken ct)
    {
        await _refresh.WaitAsync(ct);
        try
        {
            // Another call may have renewed it while this one waited.
            var current = await tokens.GetAsync() ?? throw new SignedOutException();
            if (current.AccessToken != used.AccessToken) return current;

            using var response = await http.PostAsJsonAsync("account/refresh", new RefreshRequest(current.RefreshToken), Json, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await tokens.SetAsync(null);
                throw new SignedOutException();
            }
            if (!response.IsSuccessStatusCode) throw await ProblemAsync(response, ct);

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(Json, ct) ?? throw new ApiException("server");
            var renewed = current with { AccessToken = token.AccessToken, RefreshToken = token.RefreshToken, ExpiresAtUtc = ExpiresAt(token) };
            await tokens.SetAsync(renewed);
            return renewed;
        }
        finally
        {
            _refresh.Release();
        }
    }

    // A minute early, so a token doesn't expire on its way to the server.
    private DateTime ExpiresAt(TokenResponse token) =>
        time.GetUtcNow().UtcDateTime.AddSeconds(Math.Max(0, token.ExpiresIn - 60));

    private static async Task<ApiException> ProblemAsync(HttpResponseMessage response, CancellationToken ct)
    {
        ApiProblem? problem = null;
        try { problem = await response.Content.ReadFromJsonAsync<ApiProblem>(Json, ct); }
        catch (JsonException) { }
        catch (NotSupportedException) { }

        return new ApiException(response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => problem?.Detail == "LockedOut" ? "locked" : "credentials",
            HttpStatusCode.TooManyRequests => "busy",
            HttpStatusCode.BadRequest => problem?.FirstErrorCode ?? "invalid",
            _ => "server"
        });
    }
}
