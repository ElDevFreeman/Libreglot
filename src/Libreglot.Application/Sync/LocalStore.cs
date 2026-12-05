using System.Globalization;
using System.Text.Json;
using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;

namespace Libreglot.Application.Sync;

/// <summary>Key/value storage a <see cref="LocalStore"/> keeps its records in (the browser's IndexedDB).</summary>
public interface ILocalStorage
{
    Task<IReadOnlyDictionary<string, string>> LoadAsync();

    /// <param name="changes">Values to write; null deletes the key.</param>
    Task SaveAsync(IReadOnlyDictionary<string, string?> changes);
}

/// <summary>
/// The learner's progress where there's no database (the browser): kept in memory, written through to an
/// <see cref="ILocalStorage"/>, and synced with the server by the same rules as the apps' SQLite (see DeviceSync):
/// sessions are append-only, the rest is last-write-wins. A guest's progress stays here and goes to the account when
/// they sign in. Call <see cref="LoadAsync"/> once before use.
/// </summary>
public sealed class LocalStore(ILocalStorage storage, LocalChanges changes, TimeProvider time)
    : IPracticeSessionRepository, IReviewRepository, ISongRepository, IPreferenceStore, ISyncStore
{
    private const string Session = "s:", Review = "r:", SongKey = "g:", LyricsKey = "l:", Preference = "p:", Meta = "m:";
    private const string CursorKey = Meta + "cursor", AccountKey = Meta + "account", VersionKey = Meta + "version";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<Guid, Row<SessionChange>> _sessions = [];
    private readonly Dictionary<Guid, Row<ReviewChange>> _reviews = [];
    private readonly Dictionary<Guid, Row<SongChange>> _songs = [];
    // Kept apart from the songs: they never leave this browser.
    private readonly Dictionary<Guid, string> _lyrics = [];
    private readonly Dictionary<string, Row<PreferenceChange>> _preferences = [];
    private readonly Dictionary<string, string> _meta = [];
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _version;

    private sealed class Row<T>(T value, bool pending)
    {
        public T Value { get; set; } = value;
        public bool Pending { get; set; } = pending;

        /// <summary>Bumped on every local change, so a sync only clears what it actually sent.</summary>
        public long Version { get; set; }
    }

    private sealed record Stored<T>(T Value, bool Pending);

    public async Task LoadAsync()
    {
        var stored = await storage.LoadAsync();
        var moved = new Dictionary<string, string?>();
        foreach (var (key, value) in stored)
        {
            try
            {
                switch (key[..2])
                {
                    case Session: Read(_sessions, value, v => v.Id); break;
                    case Review: Read(_reviews, value, v => v.Id); break;
                    case SongKey:
                        Read(_songs, value, v => v.Id);
                        // Songs saved before the lyrics had their own key carry them inside.
                        if (OldLyrics(value) is { } old && Guid.TryParse(key[2..], out var id) && !stored.ContainsKey(LyricsKey + id))
                        {
                            _lyrics[id] = old;
                            moved[LyricsKey + id] = old;
                            moved[key] = JsonSerializer.Serialize(JsonSerializer.Deserialize<Stored<SongChange>>(value, Json), Json);
                        }
                        break;
                    case LyricsKey:
                        if (Guid.TryParse(key[2..], out var songId)) _lyrics[songId] = value;
                        break;
                    case Preference: Read(_preferences, value, v => v.Key); break;
                    case Meta: _meta[key] = value; break;
                }
            }
            catch (JsonException)
            {
                // A record this version can't read: skip it rather than lose everything else.
            }
        }
        if (moved.Count > 0) await storage.SaveAsync(moved);
    }

    private static string? OldLyrics(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.Object
               && value.TryGetProperty("lyrics", out var lyrics) && lyrics.ValueKind == JsonValueKind.String
               && lyrics.GetString() is { Length: > 0 } text
            ? text
            : null;
    }

    private static void Read<TKey, T>(Dictionary<TKey, Row<T>> rows, string json, Func<T, TKey> key) where TKey : notnull
    {
        var stored = JsonSerializer.Deserialize<Stored<T>>(json, Json);
        if (stored is { Value: { } value }) rows[key(value)] = new Row<T>(value, stored.Pending);
    }

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    // ---- Practice sessions

    public async Task AddAsync(PracticeSession session, CancellationToken ct = default)
    {
        var row = Changed(new Row<SessionChange>(new SessionChange(session.Id, session.CourseId, session.Activity,
            session.CorrectAnswers, session.TotalQuestions, session.XpEarned, session.CompletedAtUtc), true));
        _sessions[session.Id] = row;
        await WriteAsync(Entry(Session, session.Id, row));
    }

    Task<IReadOnlyList<PracticeSession>> IPracticeSessionRepository.GetByCourseAsync(string courseId, CancellationToken ct) =>
        Sessions(s => s.CourseId == courseId);

    public Task<IReadOnlyList<PracticeSession>> GetAllAsync(CancellationToken ct = default) => Sessions(_ => true);

    private Task<IReadOnlyList<PracticeSession>> Sessions(Func<SessionChange, bool> filter) =>
        Task.FromResult<IReadOnlyList<PracticeSession>>(_sessions.Values.Select(r => r.Value).Where(filter)
            .OrderBy(s => s.CompletedAtUtc)
            .Select(s => PracticeSession.Restore(s.Id, s.CourseId, s.Activity, s.CorrectAnswers, s.TotalQuestions, s.CompletedAtUtc))
            .ToList());

    // ---- Review items

    Task<IReadOnlyList<ReviewItem>> IReviewRepository.GetByCourseAsync(string courseId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ReviewItem>>(_reviews.Values.Where(r => r.Value.CourseId == courseId)
            .Select(r => ToItem(r.Value)).ToList());

    public Task<ReviewItem?> FindAsync(string courseId, ReviewKind kind, string key, CancellationToken ct = default) =>
        Task.FromResult(FindReview(courseId, kind, key) is { } row ? ToItem(row.Value) : null);

    public async Task SaveAsync(ReviewItem item, CancellationToken ct = default)
    {
        var row = Changed(new Row<ReviewChange>(new ReviewChange(item.Id, item.CourseId, item.Kind, item.Key, item.Repetitions,
            item.IntervalDays, item.Ease, item.Lapses, item.DueAtUtc, item.LastReviewedAtUtc, Now), true));
        _reviews[item.Id] = row;
        await WriteAsync(Entry(Review, item.Id, row));
    }

    private Row<ReviewChange>? FindReview(string courseId, ReviewKind kind, string key) =>
        _reviews.Values.FirstOrDefault(r => r.Value.CourseId == courseId && r.Value.Kind == kind && r.Value.Key == key);

    private static ReviewItem ToItem(ReviewChange r) =>
        ReviewItem.Restore(r.Id, r.CourseId, r.Kind, r.Key, r.Repetitions, r.IntervalDays, r.Ease, r.Lapses, r.DueAtUtc, r.LastReviewedAtUtc);

    // ---- Songs (deleted ones stay as tombstones, so the deletion reaches the other devices)

    Task<IReadOnlyList<Song>> ISongRepository.GetByCourseAsync(string courseId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Song>>(_songs.Values.Select(r => r.Value)
            .Where(s => !s.Deleted && s.CourseId == courseId).Select(ToSong).ToList());

    public Task<Song?> GetAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_songs.TryGetValue(id, out var row) && !row.Value.Deleted ? ToSong(row.Value) : null);

    public async Task SaveAsync(Song song, CancellationToken ct = default)
    {
        var row = Changed(new Row<SongChange>(new SongChange(song.Id, song.CourseId, song.VideoId, song.Title, song.Artist,
            song.LyricsId, song.LineCount, song.DurationSeconds, song.OffsetSeconds, song.LinesDone, song.TimesCompleted,
            song.AddedAtUtc, song.LastPracticedAtUtc, Deleted: false, Now, song.LineScores, song.BestScore), true));
        _songs[song.Id] = row;
        var entries = new Dictionary<string, string?>();
        Put(entries, Entry(SongKey, song.Id, row));
        if (song.Lyrics.Length > 0 && _lyrics.GetValueOrDefault(song.Id) != song.Lyrics)
        {
            _lyrics[song.Id] = song.Lyrics;
            entries[LyricsKey + song.Id] = song.Lyrics;
        }
        await storage.SaveAsync(entries);
        changes.Notify();
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (!_songs.TryGetValue(id, out var row) || row.Value.Deleted) return;
        row.Value = row.Value with { Deleted = true, UpdatedAtUtc = Now };
        row.Pending = true;
        Changed(row);
        _lyrics.Remove(id);
        var entries = new Dictionary<string, string?> { [LyricsKey + id] = null };
        Put(entries, Entry(SongKey, id, row));
        await storage.SaveAsync(entries);
        changes.Notify();
    }

    private Song ToSong(SongChange s) =>
        Song.Restore(s.Id, s.CourseId, s.VideoId, s.Title, s.Artist, _lyrics.GetValueOrDefault(s.Id, ""), s.LineCount,
            s.DurationSeconds, s.OffsetSeconds, s.LinesDone, s.TimesCompleted, s.AddedAtUtc, s.LastPracticedAtUtc, s.LineScores,
            s.BestScore, s.LyricsId);

    // ---- Preferences

    Task<string?> IPreferenceStore.GetAsync(string key, CancellationToken ct) =>
        Task.FromResult(_preferences.TryGetValue(key, out var row) ? row.Value.Value : null);

    public async Task SetAsync(string key, string value, CancellationToken ct = default)
    {
        if (_preferences.TryGetValue(key, out var existing) && existing.Value.Value == value) return;
        var row = Changed(new Row<PreferenceChange>(new PreferenceChange(key, value, Now), true));
        _preferences[key] = row;
        await WriteAsync(Entry(Preference, key, row));
    }

    // ---- Sync

    public Task<string?> GetAccountAsync(CancellationToken ct = default) => Task.FromResult(_meta.GetValueOrDefault(AccountKey));

    public async Task BindAsync(string accountId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);
        await _gate.WaitAsync(ct);
        try
        {
            if (_meta.GetValueOrDefault(AccountKey) == accountId) return;
            var dirty = new Dictionary<string, string?>();
            MarkAll(_sessions, Session, dirty);
            MarkAll(_reviews, Review, dirty);
            MarkAll(_songs, SongKey, dirty);
            MarkAll(_preferences, Preference, dirty);
            SetMeta(CursorKey, null, dirty);
            SetMeta(AccountKey, accountId, dirty);
            await storage.SaveAsync(dirty);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UnbindAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var dirty = new Dictionary<string, string?>();
            SetMeta(AccountKey, null, dirty);
            SetMeta(CursorKey, null, dirty);
            await storage.SaveAsync(dirty);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> SyncAsync(Func<SyncRequest, CancellationToken, Task<SyncResponse>> send, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var received = false;
            // An older version got no songs from the server (see SyncRequest.Version): start over once.
            var version = SyncRequest.CurrentVersion.ToString(CultureInfo.InvariantCulture);
            if (_meta.GetValueOrDefault(VersionKey) != version)
            {
                var reset = new Dictionary<string, string?>();
                SetMeta(CursorKey, null, reset);
                SetMeta(VersionKey, version, reset);
                await storage.SaveAsync(reset);
            }
            for (var round = 0; round < 50; round++)
            {
                DateTime? cursor = _meta.TryGetValue(CursorKey, out var c)
                    ? DateTime.Parse(c, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                    : null;
                var sessions = Outgoing(_sessions);
                var reviews = Outgoing(_reviews);
                var songs = Outgoing(_songs);
                var preferences = Outgoing(_preferences);
                var outgoing = new SyncChanges(
                    sessions.Select(x => x.Row.Value).ToList(), reviews.Select(x => x.Row.Value).ToList(),
                    songs.Select(x => x.Row.Value).ToList(), preferences.Select(x => x.Row.Value).ToList());

                var response = await send(new SyncRequest(cursor, outgoing, SyncRequest.CurrentVersion), ct);

                var dirty = new Dictionary<string, string?>();
                MarkSent(sessions, Session, s => s.Id.ToString(), dirty);
                MarkSent(reviews, Review, r => r.Id.ToString(), dirty);
                MarkSent(songs, SongKey, s => s.Id.ToString(), dirty);
                MarkSent(preferences, Preference, p => p.Key, dirty);
                Apply(response.Changes, dirty);
                SetMeta(CursorKey, response.Cursor.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture), dirty);
                await storage.SaveAsync(dirty);
                received |= response.Changes.Count > outgoing.Count;

                var full = new[] { sessions.Count, reviews.Count, songs.Count, preferences.Count }.Any(n => n >= SyncChanges.MaxPerKind);
                if (!full) break;
            }
            return received;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>What the server sent wins where it was changed later than the copy here.</summary>
    private void Apply(SyncChanges incoming, Dictionary<string, string?> dirty)
    {
        foreach (var change in incoming.Sessions)
        {
            if (_sessions.ContainsKey(change.Id)) continue;
            var row = Changed(new Row<SessionChange>(change, false));
            _sessions[change.Id] = row;
            Put(dirty, Entry(Session, change.Id, row));
        }

        // Two devices may create the same item with different ids: they are matched by what they review.
        foreach (var change in incoming.Reviews.OrderBy(r => r.UpdatedAtUtc))
        {
            var row = FindReview(change.CourseId, change.Kind, change.Key);
            if (row is null)
            {
                var id = _reviews.ContainsKey(change.Id) ? Guid.NewGuid() : change.Id;
                row = new Row<ReviewChange>(change with { Id = id }, false);
                _reviews[id] = row;
            }
            else if (change.UpdatedAtUtc > row.Value.UpdatedAtUtc)
            {
                row.Value = change with { Id = row.Value.Id };
                row.Pending = false;
            }
            else continue;
            Changed(row);
            Put(dirty, Entry(Review, row.Value.Id, row));
        }

        foreach (var change in incoming.Songs.OrderBy(s => s.UpdatedAtUtc))
        {
            var known = _songs.TryGetValue(change.Id, out var row);
            if (known && change.UpdatedAtUtc <= row!.Value.UpdatedAtUtc) continue;
            var lyricsId = known ? row!.Value.LyricsId : 0;
            var lineCount = known ? row!.Value.LineCount : 0;
            // Older apps don't send the id: the one known stays.
            var value = change.LyricsId == 0 && known ? change with { LyricsId = lyricsId } : change;
            row = Changed(new Row<SongChange>(value, false));
            _songs[change.Id] = row;
            Put(dirty, Entry(SongKey, change.Id, row));
            // Gone, or other lyrics picked on another device: these are downloaded again (SongService.EnsureLyricsAsync).
            if (change.Deleted || (known && (change.LyricsId is not 0 && change.LyricsId != lyricsId || change.LineCount != lineCount)))
            {
                _lyrics.Remove(change.Id);
                dirty[LyricsKey + change.Id] = null;
            }
        }

        foreach (var change in incoming.Preferences.OrderBy(p => p.UpdatedAtUtc))
        {
            if (_preferences.TryGetValue(change.Key, out var row) && change.UpdatedAtUtc <= row.Value.UpdatedAtUtc) continue;
            row = Changed(new Row<PreferenceChange>(change, false));
            _preferences[change.Key] = row;
            Put(dirty, Entry(Preference, change.Key, row));
        }
    }

    private static List<(Row<T> Row, long Version)> Outgoing<TKey, T>(Dictionary<TKey, Row<T>> rows) where TKey : notnull =>
        rows.Values.Where(r => r.Pending).Take(SyncChanges.MaxPerKind).Select(r => (r, r.Version)).ToList();

    /// <summary>The server has them now, unless the learner changed them again while the request was on its way.</summary>
    private static void MarkSent<T>(List<(Row<T> Row, long Version)> sent, string prefix, Func<T, string> key,
        Dictionary<string, string?> dirty)
    {
        foreach (var (row, version) in sent)
        {
            if (row.Version != version) continue;
            row.Pending = false;
            Put(dirty, Entry(prefix, key(row.Value), row));
        }
    }

    private void MarkAll<TKey, T>(Dictionary<TKey, Row<T>> rows, string prefix, Dictionary<string, string?> dirty) where TKey : notnull
    {
        foreach (var (key, row) in rows)
        {
            row.Pending = true;
            Changed(row);
            Put(dirty, Entry(prefix, key, row));
        }
    }

    private void SetMeta(string key, string? value, Dictionary<string, string?> dirty)
    {
        if (value is null) _meta.Remove(key);
        else _meta[key] = value;
        dirty[key] = value;
    }

    private Row<T> Changed<T>(Row<T> row)
    {
        row.Version = ++_version;
        return row;
    }

    private static KeyValuePair<string, string?> Entry<TKey, T>(string prefix, TKey key, Row<T> row) =>
        new(prefix + key, JsonSerializer.Serialize(new Stored<T>(row.Value, row.Pending), Json));

    private static void Put(Dictionary<string, string?> dirty, KeyValuePair<string, string?> entry) => dirty[entry.Key] = entry.Value;

    private async Task WriteAsync(KeyValuePair<string, string?> entry)
    {
        await storage.SaveAsync(new Dictionary<string, string?> { [entry.Key] = entry.Value });
        changes.Notify();
    }
}
