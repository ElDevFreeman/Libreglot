using System.Reflection;
using Libreglot.Application.Sync;
using Libreglot.Domain.Common;
using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Sync;

/// <summary>
/// Applies and reads <see cref="SyncChanges"/> on an <see cref="AppDbContext"/>. The same rules run on the server
/// (PostgreSQL) and on the devices (SQLite): a change wins when it was made later than the stored copy.
/// </summary>
internal static class SyncRows
{
    /// <summary>Stores what another party sent. Rows taken from it are no longer pending on this side.</summary>
    /// <param name="latest">Times later than this (a device with its clock ahead) are brought back to it.</param>
    public static async Task ApplyAsync(AppDbContext db, string owner, SyncChanges changes, DateTime latest, CancellationToken ct)
    {
        DateTime Clamp(DateTime value) => Utc(value) > latest ? latest : Utc(value);

        var sessionIds = changes.Sessions.Select(s => s.Id).ToList();
        var known = await db.PracticeSessions.Where(s => sessionIds.Contains(s.Id)).Select(s => s.Id).ToListAsync(ct);
        foreach (var change in changes.Sessions.DistinctBy(s => s.Id).Where(s => !known.Contains(s.Id)))
        {
            var entry = Add<PracticeSession>(db, change.Id, owner);
            Copy(entry, change with { CompletedAtUtc = Utc(change.CompletedAtUtc) });
        }

        // Two offline devices may create the same item with different ids: they are matched by what they review.
        var courses = changes.Reviews.Select(r => r.CourseId).Distinct().ToList();
        var reviews = await db.ReviewItems
            .Where(i => EF.Property<string>(i, AppDbContext.OwnerId) == owner && courses.Contains(i.CourseId)).ToListAsync(ct);
        foreach (var change in changes.Reviews.OrderBy(r => r.UpdatedAtUtc))
        {
            var updated = Clamp(change.UpdatedAtUtc);
            var value = change with
            {
                DueAtUtc = Utc(change.DueAtUtc), LastReviewedAtUtc = Utc(change.LastReviewedAtUtc), UpdatedAtUtc = updated
            };
            var item = reviews.FirstOrDefault(i => i.CourseId == change.CourseId && i.Kind == change.Kind && i.Key == change.Key);
            if (item is null)
            {
                var id = await db.ReviewItems.AnyAsync(i => i.Id == change.Id, ct) ? Guid.NewGuid() : change.Id;
                var entry = Add<ReviewItem>(db, id, owner);
                Copy(entry, value);
                reviews.Add(entry.Entity);
            }
            else if (Newer(db.Entry(item), updated))
            {
                Copy(db.Entry(item), value);
            }
        }

        var songIds = changes.Songs.Select(s => s.Id).ToList();
        var songs = await db.Songs.IgnoreQueryFilters().Where(s => songIds.Contains(s.Id)).ToListAsync(ct);
        foreach (var change in changes.Songs.OrderBy(s => s.UpdatedAtUtc))
        {
            var updated = Clamp(change.UpdatedAtUtc);
            var value = change with
            {
                AddedAtUtc = Utc(change.AddedAtUtc), LastPracticedAtUtc = Utc(change.LastPracticedAtUtc), UpdatedAtUtc = updated
            };
            var song = songs.FirstOrDefault(s => s.Id == change.Id);
            if (song is null)
            {
                var entry = Add<Song>(db, change.Id, owner);
                Copy(entry, value);
                songs.Add(entry.Entity);
            }
            else if ((string)db.Entry(song).Property(AppDbContext.OwnerId).CurrentValue! == owner && Newer(db.Entry(song), updated))
            {
                var lyricsId = song.LyricsId;
                var lineCount = song.LineCount;
                // Older apps don't send the id: the one known stays.
                Copy(db.Entry(song), change.LyricsId == 0 ? value with { LyricsId = lyricsId } : value);
                // Other lyrics were picked on another device: these are downloaded again (SongService.EnsureLyricsAsync).
                if (change.LyricsId is not 0 && change.LyricsId != lyricsId || change.LineCount != lineCount)
                    db.Entry(song).Property(nameof(Song.Lyrics)).CurrentValue = "";
            }
        }

        var keys = changes.Preferences.Select(p => p.Key).ToList();
        var preferences = await db.Preferences.Where(p => p.OwnerId == owner && keys.Contains(p.Key)).ToListAsync(ct);
        foreach (var change in changes.Preferences.OrderBy(p => p.UpdatedAtUtc))
        {
            var updated = Clamp(change.UpdatedAtUtc);
            var preference = preferences.FirstOrDefault(p => p.Key == change.Key);
            if (preference is null)
            {
                preference = new Preference { OwnerId = owner, Key = change.Key };
                db.Preferences.Add(preference);
                preferences.Add(preference);
            }
            else if (updated <= preference.UpdatedAtUtc)
            {
                continue;
            }
            preference.Value = change.Value;
            preference.UpdatedAtUtc = updated;
            preference.Pending = false;
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Everything of the owner stored after <paramref name="since"/> (everything when null).</summary>
    public static async Task<SyncChanges> ReadAsync(AppDbContext db, string owner, DateTime? since, bool pendingOnly, CancellationToken ct)
    {
        var after = since is { } s ? Utc(s) : DateTime.MinValue;
        var take = pendingOnly ? SyncChanges.MaxPerKind : int.MaxValue;

        IQueryable<T> Rows<T>(IQueryable<T> set) where T : class
        {
            var rows = set.AsNoTracking().Where(r => EF.Property<string>(r, AppDbContext.OwnerId) == owner);
            rows = pendingOnly
                ? rows.Where(r => EF.Property<bool>(r, AppDbContext.Pending))
                : rows.Where(r => EF.Property<DateTime>(r, AppDbContext.StoredAtUtc) > after);
            return rows.OrderBy(r => EF.Property<DateTime>(r, AppDbContext.StoredAtUtc)).Take(take);
        }

        var sessions = await Rows(db.PracticeSessions).ToListAsync(ct);
        var reviews = await Rows(db.ReviewItems)
            .Select(i => new { Item = i, Updated = EF.Property<DateTime>(i, AppDbContext.UpdatedAtUtc) }).ToListAsync(ct);
        var songs = await Rows(db.Songs.IgnoreQueryFilters())
            .Select(x => new
            {
                Song = x,
                Updated = EF.Property<DateTime>(x, AppDbContext.UpdatedAtUtc),
                Deleted = EF.Property<bool>(x, AppDbContext.Deleted)
            }).ToListAsync(ct);
        var preferenceRows = db.Preferences.AsNoTracking()
            .Where(p => p.OwnerId == owner && !p.Key.StartsWith(DeviceSync.LocalKeyPrefix));
        preferenceRows = pendingOnly ? preferenceRows.Where(p => p.Pending) : preferenceRows.Where(p => p.StoredAtUtc > after);
        var preferences = await preferenceRows.OrderBy(p => p.StoredAtUtc).Take(take).ToListAsync(ct);

        return new SyncChanges(
            sessions.Select(s => new SessionChange(s.Id, s.CourseId, s.Activity, s.CorrectAnswers, s.TotalQuestions, s.XpEarned,
                s.CompletedAtUtc)).ToList(),
            reviews.Select(r => new ReviewChange(r.Item.Id, r.Item.CourseId, r.Item.Kind, r.Item.Key, r.Item.Repetitions,
                r.Item.IntervalDays, r.Item.Ease, r.Item.Lapses, r.Item.DueAtUtc, r.Item.LastReviewedAtUtc, Utc(r.Updated))).ToList(),
            songs.Select(x => new SongChange(x.Song.Id, x.Song.CourseId, x.Song.VideoId, x.Song.Title, x.Song.Artist, x.Song.LyricsId,
                x.Song.LineCount, x.Song.DurationSeconds, x.Song.OffsetSeconds, x.Song.LinesDone, x.Song.TimesCompleted,
                x.Song.AddedAtUtc, x.Song.LastPracticedAtUtc, x.Deleted, Utc(x.Updated), x.Song.LineScores, x.Song.BestScore)).ToList(),
            preferences.Select(p => new PreferenceChange(p.Key, p.Value, p.UpdatedAtUtc)).ToList());
    }

    private static bool Newer(EntityEntry entry, DateTime updated) =>
        updated > (DateTime)entry.Property(AppDbContext.UpdatedAtUtc).CurrentValue!;

    private static readonly PropertyInfo IdProperty = typeof(Entity).GetProperty(nameof(Entity.Id))!;

    private static EntityEntry<T> Add<T>(AppDbContext db, Guid id, string owner) where T : Entity
    {
        var entity = (T)Activator.CreateInstance(typeof(T), nonPublic: true)!;
        IdProperty.SetValue(entity, id);
        var entry = db.Add(entity);
        entry.Property(AppDbContext.OwnerId).CurrentValue = owner;
        return entry;
    }

    /// <summary>Copies the change's values (same names as the entity's properties) into the entry; the key stays.</summary>
    private static void Copy(EntityEntry entry, object change)
    {
        foreach (var property in change.GetType().GetProperties())
        {
            if (property.Name == nameof(Entity.Id) || entry.Metadata.FindProperty(property.Name) is null) continue;
            entry.Property(property.Name).CurrentValue = property.GetValue(change);
        }
        if (entry.Metadata.FindProperty(AppDbContext.Pending) is not null)
            entry.Property(AppDbContext.Pending).CurrentValue = false;
    }

    internal static DateTime Utc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static DateTime? Utc(DateTime? value) => value is { } v ? Utc(v) : null;
}
