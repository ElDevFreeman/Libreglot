using System.Text.Json;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Sync;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using Libreglot.Infrastructure.Persistence.Sqlite.Repositories;
using Libreglot.Infrastructure.Persistence.Sqlite.Sync;

namespace Libreglot.Application.Tests.Persistence;

/// <summary>Two offline devices of the same learner meet through the server.</summary>
public abstract class SyncTests : IAsyncLifetime
{
    private const string Account = "u:ana";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private TestDatabase _server = default!;
    private Device _phone = default!;
    private Device _laptop = default!;

    protected abstract bool Postgres { get; }

    public async Task InitializeAsync()
    {
        _server = await TestDatabase.CreateAsync(Postgres);
        _phone = new Device(await TestDatabase.CreateAsync(postgres: false), this);
        _laptop = new Device(await TestDatabase.CreateAsync(postgres: false), this);
    }

    public async Task DisposeAsync()
    {
        if (_server is not null) await _server.DisposeAsync();
        if (_phone is not null) await _phone.Db.DisposeAsync();
        if (_laptop is not null) await _laptop.Db.DisposeAsync();
    }

    [SkippableFact]
    public async Task Progress_made_on_one_device_reaches_the_other()
    {
        var now = DateTime.UtcNow;
        await _phone.Sessions.AddAsync(new PracticeSession("en-es", PracticeActivity.Dictation, 4, 5, now));
        var apple = new ReviewItem("en-es", ReviewKind.Word, "apple", now);
        apple.Fail(now);
        await _phone.Reviews.SaveAsync(apple);
        var song = Song(now);
        song.Advance(3, now);
        await _phone.Songs.SaveAsync(song);
        await _phone.Preferences.SetAsync("course", "fr-es");

        await _phone.SyncAsync();
        await _laptop.SyncAsync();

        var session = Assert.Single(await _laptop.Sessions.GetAllAsync());
        Assert.Equal(PracticeActivity.Dictation, session.Activity);
        Assert.Equal(DateTimeKind.Utc, session.CompletedAtUtc.Kind);
        var review = await _laptop.Reviews.FindAsync("en-es", ReviewKind.Word, "apple");
        Assert.Equal(apple.Lapses, review!.Lapses);
        Assert.Equal(apple.Ease, review.Ease);
        Assert.Equal(3, (await _laptop.Songs.GetAsync(song.Id))!.LinesDone);
        Assert.Equal("fr-es", await _laptop.Preferences.GetAsync("course"));
    }

    [SkippableFact]
    public async Task Syncing_again_sends_nothing_twice()
    {
        await _phone.Sessions.AddAsync(new PracticeSession("en-es", PracticeActivity.Dictation, 4, 5, DateTime.UtcNow));
        await _phone.SyncAsync();
        await _phone.SyncAsync();
        await _laptop.SyncAsync();
        await _laptop.SyncAsync();

        Assert.Single(await _laptop.Sessions.GetAllAsync());
        Assert.Single(await _phone.Sessions.GetAllAsync());
        Assert.Equal(0, _phone.LastSent);
    }

    [SkippableFact]
    public async Task The_later_change_wins_on_every_device()
    {
        var now = DateTime.UtcNow;
        // Both devices, offline, start reviewing the same word: two items with different ids.
        var onPhone = new ReviewItem("en-es", ReviewKind.Word, "house", now);
        onPhone.Fail(now);
        await _phone.Reviews.SaveAsync(onPhone);
        await _phone.Preferences.SetAsync("course", "en-es");
        await Task.Delay(20);
        var onLaptop = new ReviewItem("en-es", ReviewKind.Word, "house", now);
        onLaptop.Fail(now);
        onLaptop.Fail(now);
        await _laptop.Reviews.SaveAsync(onLaptop);
        await _laptop.Preferences.SetAsync("course", "fr-es");

        await _laptop.SyncAsync();
        await _phone.SyncAsync();
        await _laptop.SyncAsync();

        foreach (var device in new[] { _phone, _laptop })
        {
            var items = await device.Reviews.GetByCourseAsync("en-es");
            Assert.Equal(onLaptop.Ease, Assert.Single(items).Ease);
            Assert.Equal("fr-es", await device.Preferences.GetAsync("course"));
        }
    }

    [SkippableFact]
    public async Task Deleting_a_song_deletes_it_everywhere()
    {
        var song = Song(DateTime.UtcNow);
        await _phone.Songs.SaveAsync(song);
        await _phone.SyncAsync();
        await _laptop.SyncAsync();
        Assert.NotNull(await _laptop.Songs.GetAsync(song.Id));

        await _laptop.Songs.DeleteAsync(song.Id);
        await _laptop.SyncAsync();
        await _phone.SyncAsync();

        Assert.Null(await _phone.Songs.GetAsync(song.Id));
        Assert.Empty(await _phone.Songs.GetByCourseAsync("en-es"));
    }

    [SkippableFact]
    public async Task What_was_done_before_signing_in_goes_to_the_account()
    {
        var phone = new Device(await TestDatabase.CreateAsync(postgres: false), this, bind: false);
        try
        {
            await phone.Sessions.AddAsync(new PracticeSession("en-es", PracticeActivity.WordScramble, 2, 2, DateTime.UtcNow));
            await phone.Sync.BindAsync(Account);
            await phone.SyncAsync();
            await _laptop.SyncAsync();

            Assert.Equal(PracticeActivity.WordScramble, Assert.Single(await _laptop.Sessions.GetAllAsync()).Activity);
            Assert.Equal(Account, await phone.Sync.GetAccountAsync());
        }
        finally
        {
            await phone.Db.DisposeAsync();
        }
    }

    [SkippableFact]
    public async Task The_server_rejects_impossible_changes()
    {
        var request = new SyncRequest(null, SyncChanges.Empty with
        {
            Sessions = [new SessionChange(Guid.NewGuid(), "en-es", PracticeActivity.Dictation, 9, 5, 1000, DateTime.UtcNow)]
        });

        Assert.NotNull(SyncValidation.Validate(request));
        Assert.Null(SyncValidation.Validate(new SyncRequest(null, SyncChanges.Empty)));
    }

    [SkippableFact]
    public async Task The_lyrics_never_leave_the_device()
    {
        var song = Song(DateTime.UtcNow);
        await _phone.Songs.SaveAsync(song);
        await _phone.SyncAsync();
        await _laptop.SyncAsync();

        await using (var db = _server.CreateDbContext())
            Assert.Equal("", Assert.Single(db.Songs).Lyrics);
        Assert.Equal(song.Lyrics, (await _phone.Songs.GetAsync(song.Id))!.Lyrics);
        var copy = (await _laptop.Songs.GetAsync(song.Id))!;
        Assert.Equal("", copy.Lyrics);
        Assert.Equal(42, copy.LyricsId);

        // Downloaded again on the laptop, they stay there when the phone changes the song.
        copy.UseLyrics(42, song.Lyrics, song.LineCount);
        await _laptop.Songs.SaveAsync(copy);
        song.Advance(1, DateTime.UtcNow);
        await _phone.Songs.SaveAsync(song);
        await _phone.SyncAsync();
        await _laptop.SyncAsync();
        copy = (await _laptop.Songs.GetAsync(song.Id))!;
        Assert.Equal(song.Lyrics, copy.Lyrics);
        Assert.Equal(1, copy.LinesDone);
    }

    [SkippableFact]
    public async Task Older_apps_get_no_songs_without_lyrics()
    {
        await _phone.Songs.SaveAsync(Song(DateTime.UtcNow));
        await _phone.SyncAsync();

        var response = await SendAsync(new SyncRequest(null, SyncChanges.Empty), default);
        Assert.Empty(response.Changes.Songs);
        response = await SendAsync(new SyncRequest(null, SyncChanges.Empty, SyncRequest.CurrentVersion), default);
        Assert.Single(response.Changes.Songs);
    }

    private static Song Song(DateTime now) =>
        new("en-es", "dQw4w9WgXcQ", "Song", "Artist", "[00:01.00] one\n[00:02.00] two", 5, 180, now, lyricsId: 42);

    private async Task<SyncResponse> SendAsync(SyncRequest request, CancellationToken ct)
    {
        var sent = JsonSerializer.Deserialize<SyncRequest>(JsonSerializer.Serialize(request, Json), Json)!;
        Assert.Null(SyncValidation.Validate(sent));
        var response = await new ServerSync(_server, TimeProvider.System).SyncAsync(Account, sent, ct);
        return JsonSerializer.Deserialize<SyncResponse>(JsonSerializer.Serialize(response, Json), Json)!;
    }

    private sealed class Device
    {
        private readonly SyncTests _test;
        private readonly bool _bind;

        public Device(TestDatabase db, SyncTests test, bool bind = true)
        {
            Db = db;
            _test = test;
            _bind = bind;
            var user = new LocalUser();
            Sessions = new PracticeSessionRepository(db, user, new LocalChanges());
            Reviews = new ReviewRepository(db, user, new LocalChanges());
            Songs = new SongRepository(db, user, new LocalChanges());
            Preferences = new SqlitePreferenceStore(db, user, new LocalChanges());
            Sync = new DeviceSync(db);
        }

        public TestDatabase Db { get; }
        public IPracticeSessionRepository Sessions { get; }
        public IReviewRepository Reviews { get; }
        public ISongRepository Songs { get; }
        public IPreferenceStore Preferences { get; }
        public DeviceSync Sync { get; }
        public int LastSent { get; private set; }

        public async Task SyncAsync()
        {
            if (_bind) await Sync.BindAsync(Account);
            await Sync.SyncAsync((request, ct) =>
            {
                LastSent = request.Changes.Count;
                return _test.SendAsync(request, ct);
            });
        }
    }

    private sealed class LocalUser : IUserContext
    {
        public ValueTask<string> GetOwnerIdAsync(CancellationToken ct = default) => ValueTask.FromResult("");
    }
}

public sealed class SqliteSyncTests : SyncTests
{
    protected override bool Postgres => false;
}

public sealed class PostgresSyncTests : SyncTests
{
    protected override bool Postgres => true;
}
