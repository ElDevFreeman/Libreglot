using System.Security.Claims;
using Libreglot.Application.Api;
using Libreglot.Infrastructure.Persistence.Sqlite.Sync;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Libreglot.Api.Accounts;

/// <summary>Where the apps may be sent back to after signing in with Google.</summary>
public sealed class ClientOptions
{
    /// <summary>Origins of the web app (also allowed by CORS), e.g. <c>https://libreglot.pages.dev</c>.</summary>
    public string[] Origins { get; set; } = [];

    /// <summary>Custom URI scheme of the native app (<c>libreglot://</c> callbacks).</summary>
    public string AppScheme { get; set; } = "libreglot";
}

/// <summary>
/// Accounts are e-mail + password (Identity's <c>/account/register</c>, <c>/account/login</c>, <c>/account/refresh</c>,
/// with bearer tokens) or Google. Google can't hand tokens to an app directly, so the browser goes through the API:
/// <c>GET /account/google?returnUrl=…</c> → Google → back to the app's <c>returnUrl#code=…</c>, and the app trades the
/// short-lived code for tokens with <c>POST /account/google/token</c>.
/// </summary>
public static class AccountEndpoints
{
    public const string GoogleScheme = "Google";
    private const string CodePurpose = "Libreglot.Api.GoogleCode";
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(2);

    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/account").WithTags("Account").RequireRateLimiting(RateLimits.Account);
        group.MapIdentityApi<IdentityUser>();

        group.MapGet("/providers", async (IAuthenticationSchemeProvider schemes) =>
            new ProvidersResponse(await schemes.GetSchemeAsync(GoogleScheme) is not null));

        group.MapGet("/me", (ClaimsPrincipal user) =>
                new MeResponse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", user.FindFirstValue(ClaimTypes.Name) ?? ""))
            .RequireAuthorization();

        // Deletes the account and all the progress the server keeps for it. The devices keep their own copy.
        group.MapDelete("", async (ClaimsPrincipal principal, UserManager<IdentityUser> users, ServerSync sync,
            CancellationToken ct) =>
        {
            if (await users.GetUserAsync(principal) is not { } user) return Results.Unauthorized();
            await sync.DeleteAsync(ApiEndpoints.Owner(principal), ct);
            var deleted = await users.DeleteAsync(user);
            return deleted.Succeeded ? Results.NoContent() : Results.Problem(statusCode: StatusCodes.Status500InternalServerError);
        }).RequireAuthorization();

        group.MapGet("/google", (string returnUrl, SignInManager<IdentityUser> signIn, IOptions<ClientOptions> clients,
            IAuthenticationSchemeProvider schemes) =>
        {
            if (!IsClient(returnUrl, clients.Value)) return Results.BadRequest("returnUrl is not one of the apps.");
            var redirect = "/account/google/callback?returnUrl=" + Uri.EscapeDataString(returnUrl);
            var properties = signIn.ConfigureExternalAuthenticationProperties(GoogleScheme, redirect);
            return Results.Challenge(properties, [GoogleScheme]);
        });

        group.MapGet("/google/callback", async (string returnUrl, string? remoteError, SignInManager<IdentityUser> signIn,
            IDataProtectionProvider protection, IOptions<ClientOptions> clients, TimeProvider clock, HttpContext http) =>
        {
            if (!IsClient(returnUrl, clients.Value)) return Results.BadRequest("returnUrl is not one of the apps.");
            var user = remoteError is null ? await FindOrCreateAsync(signIn) : null;
            await http.SignOutAsync(IdentityConstants.ExternalScheme);
            if (user is null) return Results.Redirect(Callback(returnUrl, clients.Value, "error=external"));

            var code = Codes(protection).Protect(user.Id, clock.GetUtcNow().Add(CodeLifetime));
            return Results.Redirect(Callback(returnUrl, clients.Value, "code=" + Uri.EscapeDataString(code)));
        }).ExcludeFromDescription();

        group.MapPost("/google/token", async ([FromBody] GoogleCodeRequest request, SignInManager<IdentityUser> signIn,
            IDataProtectionProvider protection) =>
        {
            string userId;
            try { userId = Codes(protection).Unprotect(request.Code); }
            catch (System.Security.Cryptography.CryptographicException) { return Results.Unauthorized(); }

            var user = await signIn.UserManager.FindByIdAsync(userId);
            if (user is null || !await signIn.CanSignInAsync(user)) return Results.Unauthorized();

            // Same as Identity's /login: the bearer handler writes the tokens to the response.
            signIn.AuthenticationScheme = IdentityConstants.BearerScheme;
            await signIn.SignInAsync(user, isPersistent: false, GoogleScheme);
            return Results.Empty;
        });
    }

    /// <summary>Signs in with the Google account, linking it to the account with the same (verified) e-mail.</summary>
    private static async Task<IdentityUser?> FindOrCreateAsync(SignInManager<IdentityUser> signIn)
    {
        var info = await signIn.GetExternalLoginInfoAsync();
        if (info is null) return null;

        var users = signIn.UserManager;
        if (await users.FindByLoginAsync(info.LoginProvider, info.ProviderKey) is { } known) return known;

        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email)) return null;
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            if (!(await users.CreateAsync(user)).Succeeded) return null;
        }
        return (await users.AddLoginAsync(user, info)).Succeeded ? user : null;
    }

    private static ITimeLimitedDataProtector Codes(IDataProtectionProvider protection) =>
        protection.CreateProtector(CodePurpose).ToTimeLimitedDataProtector();

    /// <summary>
    /// The web app gets the result in the fragment, which never reaches its static host's logs. Native apps listen on
    /// their URI scheme or, on Windows, on a loopback port (RFC 8252), and read the query.
    /// </summary>
    private static string Callback(string returnUrl, ClientOptions clients, string result) =>
        IsWeb(new Uri(returnUrl), clients)
            ? returnUrl + "#" + result
            : returnUrl + (returnUrl.Contains('?') ? "&" : "?") + result;

    private static bool IsWeb(Uri uri, ClientOptions clients)
    {
        var origin = uri.GetLeftPart(UriPartial.Authority);
        return clients.Origins.Any(o => string.Equals(o.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsNative(Uri uri, ClientOptions clients) =>
        uri.Scheme == clients.AppScheme || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback && !uri.IsDefaultPort);

    internal static bool IsClient(string returnUrl, ClientOptions clients) =>
        Uri.TryCreate(returnUrl, UriKind.Absolute, out var uri) && (IsWeb(uri, clients) || IsNative(uri, clients));
}
