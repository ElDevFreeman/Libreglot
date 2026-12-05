using Libreglot.Application.Accounts;
using Libreglot.Application.Sync;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using Libreglot.Infrastructure.Persistence.Sqlite.Repositories;
using Libreglot.Infrastructure.Persistence.Sqlite.Sync;
using Libreglot.Application.Tests.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace Libreglot.Application.Tests.Api;

/// <summary>The real API (in memory, on a fresh PostgreSQL database) and devices that sync through it.</summary>
public sealed class ApiTests : IAsyncLifetime
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("LIBREGLOT_TEST_POSTGRES");
    private readonly string _database = $"libreglot_api_test_{Guid.NewGuid():N}";
    private WebApplicationFactory<Program>? _api;
    private readonly List<TestDatabase> _devices = [];

    public Task InitializeAsync() => Task.CompletedTask;

    private WebApplicationFactory<Program> Api()
    {
        Skip.If(string.IsNullOrWhiteSpace(Server), "Set LIBREGLOT_TEST_POSTGRES to run the API tests.");
        return _api ??= new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("ConnectionStrings:Libreglot", $"{Server};Database={_database};Pooling=False");
        });
    }

    [SkippableFact]
    public async Task Progress_made_before_signing_in_reaches_the_other_device()
    {
        var phone = await DeviceAsync();
        var laptop = await DeviceAsync();

        await phone.Sessions.AddAsync(new PracticeSession("en-es", PracticeActivity.Dictation, 4, 5, DateTime.UtcNow));
        await phone.Preferences.SetAsync("course", "en-es");
        await phone.Account.RegisterAsync("ana@example.com", "secreto123");
        Assert.Equal(SyncState.Synced, phone.Account.Status.State);

        await laptop.Account.LoginAsync("ana@example.com", "secreto123");
        Assert.Equal(SyncState.Synced, laptop.Account.Status.State);
        var sessions = await laptop.Sessions.GetAllAsync();
        Assert.Equal(PracticeActivity.Dictation, Assert.Single(sessions).Activity);
        Assert.Equal("en-es", await laptop.Preferences.GetAsync("course"));
    }

    [SkippableFact]
    public async Task An_expired_access_token_is_renewed()
    {
        var device = await DeviceAsync();
        await device.Account.RegisterAsync("leo@example.com", "secreto123");
        var stored = await device.Tokens.GetAsync();
        await device.Tokens.SetAsync(stored! with { ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1) });

        await device.Sessions.AddAsync(new PracticeSession("en-es", PracticeActivity.WordScramble, 1, 2, DateTime.UtcNow));
        await device.Account.SyncAsync();

        Assert.Equal(SyncState.Synced, device.Account.Status.State);
        Assert.NotEqual(stored.AccessToken, (await device.Tokens.GetAsync())!.AccessToken);
    }

    [SkippableFact]
    public async Task A_rejected_refresh_token_asks_to_sign_in_again_and_keeps_the_progress()
    {
        var device = await DeviceAsync();
        await device.Account.RegisterAsync("eva@example.com", "secreto123");
        var stored = await device.Tokens.GetAsync();
        await device.Tokens.SetAsync(stored! with { AccessToken = "x", RefreshToken = "y", ExpiresAtUtc = DateTime.MinValue });

        await device.Sessions.AddAsync(new PracticeSession("en-es", PracticeActivity.Dictation, 1, 1, DateTime.UtcNow));
        await device.Account.SyncAsync();

        Assert.Equal(SyncState.SignedOut, device.Account.Status.State);
        Assert.Single(await device.Sessions.GetAllAsync());
    }

    [SkippableFact]
    public async Task Wrong_password_and_duplicate_accounts_get_their_codes()
    {
        var device = await DeviceAsync();
        await device.Account.RegisterAsync("max@example.com", "secreto123");

        var wrong = await Assert.ThrowsAsync<ApiException>(() => device.Api.LoginAsync("max@example.com", "otra-clave"));
        Assert.Equal("credentials", wrong.Code);
        var duplicate = await Assert.ThrowsAsync<ApiException>(() => device.Api.RegisterAsync("max@example.com", "secreto123"));
        Assert.Equal("DuplicateUserName", duplicate.Code);
    }

    [SkippableFact]
    public async Task A_browser_guest_and_an_app_share_the_account()
    {
        var api = Api();
        var browser = new LocalStore(new MemoryStorage(), new LocalChanges(), TimeProvider.System);
        await browser.LoadAsync();
        var tokens = new MemoryTokens();
        var browserApi = new LibreglotApi(api.CreateClient(), tokens, TimeProvider.System);
        using var browserAccount = new AccountSession(browserApi, tokens, browser, new LocalChanges(), TimeProvider.System);

        var item = new ReviewItem("en-es", ReviewKind.Word, "apple", DateTime.UtcNow);
        item.Fail(DateTime.UtcNow);
        await browser.SaveAsync(item);
        await browser.AddAsync(new PracticeSession("en-es", PracticeActivity.NewWords, 3, 3, DateTime.UtcNow));
        var song = new Song("en-es", "dQw4w9WgXcQ", "Song", "Artist", "[00:01.00] hi", 1, 60, DateTime.UtcNow);
        await browser.SaveAsync(song);
        await browserAccount.RegisterAsync("zoe@example.com", "secreto123");
        Assert.Equal(SyncState.Synced, browserAccount.Status.State);

        var app = await DeviceAsync();
        await app.Account.LoginAsync("zoe@example.com", "secreto123");
        Assert.Single(await app.Sessions.GetAllAsync());

        // The app deletes the song; the browser picks up the deletion.
        await app.Songs.DeleteAsync(song.Id);
        await app.Account.SyncAsync();
        await browserAccount.SyncAsync();
        Assert.Null(await browser.GetAsync(song.Id));
        Assert.NotNull((await browser.FindAsync("en-es", ReviewKind.Word, "apple"))!.LastReviewedAtUtc);

        // A fresh browser load reads it all back from storage.
        var storage = new MemoryStorage();
        var first = new LocalStore(storage, new LocalChanges(), TimeProvider.System);
        await first.LoadAsync();
        await first.SetAsync("course", "fr-es");
        var reloaded = new LocalStore(storage, new LocalChanges(), TimeProvider.System);
        await reloaded.LoadAsync();
        Assert.Equal("fr-es", await ((Abstractions.IPreferenceStore)reloaded).GetAsync("course"));
    }

    [SkippableFact]
    public async Task Deleting_the_account_removes_it_and_its_progress_from_the_server()
    {
        var phone = await DeviceAsync();
        await phone.Sessions.AddAsync(new PracticeSession("en-es", PracticeActivity.Dictation, 4, 5, DateTime.UtcNow));
        await phone.Account.RegisterAsync("ines@example.com", "secreto123");

        await phone.Account.DeleteAccountAsync();
        Assert.False(phone.Account.Status.SignedIn);
        // The device keeps what it had.
        Assert.Single(await phone.Sessions.GetAllAsync());

        var wrong = await Assert.ThrowsAsync<ApiException>(() => phone.Api.LoginAsync("ines@example.com", "secreto123"));
        Assert.Equal("credentials", wrong.Code);
        // A new account with the same e-mail starts empty on the server.
        var laptop = await DeviceAsync();
        await laptop.Account.RegisterAsync("ines@example.com", "otra-clave1");
        Assert.Empty(await laptop.Sessions.GetAllAsync());
    }

    private async Task<Device> DeviceAsync()
    {
        var api = Api();
        var db = await TestDatabase.CreateAsync(postgres: false);
        _devices.Add(db);
        return new Device(db, api.CreateClient());
    }

    public async Task DisposeAsync()
    {
        foreach (var device in _devices) await device.DisposeAsync();
        if (_api is null) return;
        await _api.DisposeAsync();
        await using var connection = new NpgsqlConnection(Server);
        await connection.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {_database} WITH (FORCE)", connection);
        await drop.ExecuteNonQueryAsync();
    }

    private sealed class Device
    {
        public Device(TestDatabase db, HttpClient http)
        {
            var user = new Infrastructure.Services.LocalUserContext();
            // The repositories' change notifications aren't wired to the session: the tests sync explicitly.
            var changes = new LocalChanges();
            Sessions = new PracticeSessionRepository(db, user, changes);
            Preferences = new SqlitePreferenceStore(db, user, changes);
            Songs = new SongRepository(db, user, changes);
            Api = new LibreglotApi(http, Tokens, TimeProvider.System);
            Account = new AccountSession(Api, Tokens, new DeviceSync(db), new LocalChanges(), TimeProvider.System);
        }

        public MemoryTokens Tokens { get; } = new();
        public PracticeSessionRepository Sessions { get; }
        public SqlitePreferenceStore Preferences { get; }
        public SongRepository Songs { get; }
        public LibreglotApi Api { get; }
        public AccountSession Account { get; }
    }

    private sealed class MemoryStorage : ILocalStorage
    {
        private readonly Dictionary<string, string> _values = [];

        public Task<IReadOnlyDictionary<string, string>> LoadAsync() =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>(_values));

        public Task SaveAsync(IReadOnlyDictionary<string, string?> changes)
        {
            foreach (var (key, value) in changes)
            {
                if (value is null) _values.Remove(key);
                else _values[key] = value;
            }
            return Task.CompletedTask;
        }
    }

    private sealed class MemoryTokens : ITokenStore
    {
        private StoredAccount? _account;
        public Task<StoredAccount?> GetAsync() => Task.FromResult(_account);

        public Task SetAsync(StoredAccount? account)
        {
            _account = account;
            return Task.CompletedTask;
        }
    }
}
