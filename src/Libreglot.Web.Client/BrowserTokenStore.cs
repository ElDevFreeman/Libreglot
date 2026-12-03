using System.Text.Json;
using Libreglot.Application.Accounts;
using Microsoft.JSInterop;

namespace Libreglot.Web.Client;

/// <summary>The account's tokens in the browser's local storage, only readable by this site.</summary>
internal sealed class BrowserTokenStore(IJSRuntime js) : ITokenStore
{
    private const string Key = "libreglot.account";
    private StoredAccount? _cached;
    private bool _loaded;

    public async Task<StoredAccount?> GetAsync()
    {
        if (_loaded) return _cached;
        var json = await js.InvokeAsync<string?>("localStorage.getItem", Key);
        try { _cached = json is null ? null : JsonSerializer.Deserialize<StoredAccount>(json); }
        catch (JsonException) { _cached = null; }
        _loaded = true;
        return _cached;
    }

    public async Task SetAsync(StoredAccount? account)
    {
        _cached = account;
        _loaded = true;
        if (account is null) await js.InvokeVoidAsync("localStorage.removeItem", Key);
        else await js.InvokeVoidAsync("localStorage.setItem", Key, JsonSerializer.Serialize(account));
    }
}
