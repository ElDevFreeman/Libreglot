using System.Text.Json;
using Libreglot.Application.Accounts;

namespace Libreglot.Accounts;

/// <summary>The account's tokens live in the platform's secure storage (Keychain, Keystore, DPAPI).</summary>
internal sealed class SecureTokenStore : ITokenStore
{
    private const string Key = "libreglot.account";
    private StoredAccount? _cached;
    private bool _loaded;

    public async Task<StoredAccount?> GetAsync()
    {
        if (_loaded) return _cached;
        var json = await SecureStorage.Default.GetAsync(Key);
        _cached = json is null ? null : JsonSerializer.Deserialize<StoredAccount>(json);
        _loaded = true;
        return _cached;
    }

    public async Task SetAsync(StoredAccount? account)
    {
        _cached = account;
        _loaded = true;
        if (account is null) SecureStorage.Default.Remove(Key);
        else await SecureStorage.Default.SetAsync(Key, JsonSerializer.Serialize(account));
    }
}
