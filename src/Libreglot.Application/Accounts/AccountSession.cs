using Libreglot.Application.Sync;

namespace Libreglot.Application.Accounts;

public enum SyncState
{
    /// <summary>No account: the progress lives only on this device.</summary>
    Local,
    Syncing,
    Synced,
    /// <summary>The server can't be reached right now; the changes wait on the device.</summary>
    Offline,
    /// <summary>The account's session ended (e.g. not used in two months); it has to sign in again.</summary>
    SignedOut
}

public sealed record AccountStatus(string? Email, SyncState State, DateTime? LastSyncUtc)
{
    public bool SignedIn => Email is not null;
}

/// <summary>
/// The account on a device that keeps its own copy of the progress (the apps). Signing in links the device's progress
/// to the account; after that, changes go to the server shortly after they happen, and the device picks up what other
/// devices did when it starts and when it comes back online.
/// </summary>
public sealed class AccountSession : IDisposable
{
    private static readonly TimeSpan Debounce = TimeSpan.FromSeconds(3);

    private readonly LibreglotApi _api;
    private readonly ITokenStore _tokens;
    private readonly ISyncStore _store;
    private readonly LocalChanges _changes;
    private readonly TimeProvider _time;
    private readonly ITimer _timer;
    private int _running;

    public AccountSession(LibreglotApi api, ITokenStore tokens, ISyncStore store, LocalChanges changes, TimeProvider time)
    {
        _api = api;
        _tokens = tokens;
        _store = store;
        _changes = changes;
        _time = time;
        _timer = time.CreateTimer(_ => _ = SyncAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _changes.Saved += OnLocalChange;
    }

    public AccountStatus Status { get; private set; } = new(null, SyncState.Local, null);

    /// <summary>Raised when the status changes.</summary>
    public event Action<AccountStatus>? Changed;

    /// <summary>Raised after progress from other devices arrived, so pages can reload it.</summary>
    public event Action? Received;

    /// <summary>Whether this build can sign in at all (it has an API address).</summary>
    public bool Available => _api.Configured;

    public LibreglotApi Api => _api;

    /// <summary>Restores the account from the device and syncs. Call once at startup; never throws.</summary>
    public async Task StartAsync()
    {
        try
        {
            var account = await _tokens.GetAsync();
            if (account is not null) Set(Status with { Email = account.Email, State = SyncState.Synced });
        }
        catch (Exception)
        {
            // Unreadable secure storage (e.g. restored on another device): stay signed out.
            await _tokens.SetAsync(null);
        }
        await SyncAsync();
    }

    public async Task LoginAsync(string email, string password, CancellationToken ct = default) =>
        await SignedInAsync(await _api.LoginAsync(email, password, ct));

    public async Task RegisterAsync(string email, string password, CancellationToken ct = default)
    {
        await _api.RegisterAsync(email, password, ct);
        await LoginAsync(email, password, ct);
    }

    public async Task CompleteGoogleAsync(string code, CancellationToken ct = default) =>
        await SignedInAsync(await _api.ExchangeGoogleCodeAsync(code, ct));

    /// <returns>False when the learner gave up (closed the browser).</returns>
    public async Task<bool> LoginWithGoogleAsync(IBrowserSignIn browser, CancellationToken ct = default)
    {
        var code = await browser.GetGoogleCodeAsync(_api.GoogleSignInUri, ct);
        if (code is null) return false;
        await CompleteGoogleAsync(code, ct);
        return true;
    }

    /// <summary>The progress stays on the device; signing in again sends what was done meanwhile.</summary>
    public async Task LogoutAsync()
    {
        await _tokens.SetAsync(null);
        await _store.UnbindAsync();
        Set(new AccountStatus(null, SyncState.Local, null));
    }

    /// <summary>
    /// Deletes the account and its progress on the server. What is on this device stays, as after signing out; a
    /// new account would get it.
    /// </summary>
    public async Task DeleteAccountAsync(CancellationToken ct = default)
    {
        await _api.DeleteAccountAsync(ct);
        await LogoutAsync();
    }

    /// <summary>Exchanges changes with the server now. Never throws; the outcome is in <see cref="Status"/>.</summary>
    public async Task SyncAsync()
    {
        if (!_api.Configured || Status.Email is null) return;
        // One at a time; a change made during a sync is sent by the next one (see OnLocalChange).
        if (Interlocked.Exchange(ref _running, 1) == 1)
        {
            _timer.Change(Debounce, Timeout.InfiniteTimeSpan);
            return;
        }
        try
        {
            Set(Status with { State = SyncState.Syncing });
            var account = await _tokens.GetAsync() ?? throw new SignedOutException();
            if (await _store.GetAccountAsync() != account.Id) await _store.BindAsync(account.Id);

            var received = await _store.SyncAsync((request, ct) => _api.SyncAsync(request, ct));
            Set(Status with { State = SyncState.Synced, LastSyncUtc = _time.GetUtcNow().UtcDateTime });
            if (received) Received?.Invoke();
        }
        catch (SignedOutException)
        {
            Set(Status with { State = SyncState.SignedOut });
        }
        catch (Exception)
        {
            Set(Status with { State = SyncState.Offline });
        }
        finally
        {
            Volatile.Write(ref _running, 0);
        }
    }

    private async Task SignedInAsync(StoredAccount account)
    {
        Set(new AccountStatus(account.Email, SyncState.Syncing, null));
        await SyncAsync();
    }

    private void OnLocalChange()
    {
        if (Status.Email is not null) _timer.Change(Debounce, Timeout.InfiniteTimeSpan);
    }

    private void Set(AccountStatus status)
    {
        if (status == Status) return;
        Status = status;
        Changed?.Invoke(status);
    }

    public void Dispose()
    {
        _changes.Saved -= OnLocalChange;
        _timer.Dispose();
    }
}
