using Libreglot.Application.Sync;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Sync;

/// <summary>
/// A device's side of the sync. The device keeps the whole progress of its single learner (owner "") and works
/// offline; when it can reach the server it pushes what changed and pulls what other devices did.
/// </summary>
public sealed class DeviceSync(IDbContextFactory<AppDbContext> factory) : ISyncStore
{
    /// <summary>Preferences with this prefix are this device's bookkeeping and never leave it.</summary>
    public const string LocalKeyPrefix = "sync:";

    private const string Owner = "";
    private const string CursorKey = LocalKeyPrefix + "cursor";
    private const string AccountKey = LocalKeyPrefix + "account";
    private const string VersionKey = LocalKeyPrefix + "version";

    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Account this device synced with last, or null.</summary>
    public async Task<string?> GetAccountAsync(CancellationToken ct = default) => await GetLocalAsync(AccountKey, ct);

    /// <summary>
    /// Links the device to an account. Everything on the device (also what was done before signing in) is sent to it
    /// on the next sync; another account's progress already here is merged into it.
    /// </summary>
    public async Task BindAsync(string accountId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);
        await _gate.WaitAsync(ct);
        try
        {
            if (await GetLocalAsync(AccountKey, ct) == accountId) return;
            await using var db = await factory.CreateDbContextAsync(ct);
            await db.PracticeSessions.ExecuteUpdateAsync(u => u.SetProperty(s => EF.Property<bool>(s, AppDbContext.Pending), true), ct);
            await db.ReviewItems.ExecuteUpdateAsync(u => u.SetProperty(s => EF.Property<bool>(s, AppDbContext.Pending), true), ct);
            await db.Songs.IgnoreQueryFilters().ExecuteUpdateAsync(u => u.SetProperty(s => EF.Property<bool>(s, AppDbContext.Pending), true), ct);
            await db.Preferences.Where(p => !p.Key.StartsWith(LocalKeyPrefix)).ExecuteUpdateAsync(u => u.SetProperty(p => p.Pending, true), ct);
            await SetLocalAsync(db, CursorKey, null, ct);
            await SetLocalAsync(db, AccountKey, accountId, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Signing out keeps the progress on the device; signing in again sends what was done meanwhile.</summary>
    public async Task UnbindAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            await SetLocalAsync(db, AccountKey, null, ct);
            await SetLocalAsync(db, CursorKey, null, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Exchanges changes with the server until nothing is left to send.</summary>
    /// <param name="send">Posts the request to the server (throws when it can't be reached).</param>
    /// <returns>Whether anything arrived from the server.</returns>
    public async Task<bool> SyncAsync(Func<SyncRequest, CancellationToken, Task<SyncResponse>> send, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var received = false;
            // An older version of the app got no songs from the server (see SyncRequest.Version): start over once.
            var version = SyncRequest.CurrentVersion.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (await GetLocalAsync(VersionKey, ct) != version)
            {
                await using var db = await factory.CreateDbContextAsync(ct);
                await SetLocalAsync(db, CursorKey, null, ct);
                await SetLocalAsync(db, VersionKey, version, ct);
            }
            for (var round = 0; round < 50; round++)
            {
                await using var db = await factory.CreateDbContextAsync(ct);
                var cursor = await GetLocalAsync(CursorKey, ct) is { } c ? DateTime.Parse(c, null, System.Globalization.DateTimeStyles.RoundtripKind) : (DateTime?)null;
                var readAt = DateTime.UtcNow;
                var outgoing = await SyncRows.ReadAsync(db, Owner, null, pendingOnly: true, ct);

                var response = await send(new SyncRequest(cursor, outgoing, SyncRequest.CurrentVersion), ct);

                await MarkSentAsync(db, outgoing, readAt, ct);
                db.ChangeTracker.Clear();
                await SyncRows.ApplyAsync(db, Owner, response.Changes, latest: DateTime.MaxValue, ct);
                await SetLocalAsync(db, CursorKey, response.Cursor.ToString("O"), ct);
                received |= response.Changes.Count > outgoing.Count;

                var full = new[] { outgoing.Sessions.Count, outgoing.Reviews.Count, outgoing.Songs.Count, outgoing.Preferences.Count }
                    .Any(n => n >= SyncChanges.MaxPerKind);
                if (!full) break;
            }
            return received;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The server has them now, unless the learner changed them again while the request was on its way.</summary>
    private static async Task MarkSentAsync(AppDbContext db, SyncChanges sent, DateTime readAt, CancellationToken ct)
    {
        var sessions = sent.Sessions.Select(s => s.Id).ToList();
        var reviews = sent.Reviews.Select(r => r.Id).ToList();
        var songs = sent.Songs.Select(s => s.Id).ToList();
        var keys = sent.Preferences.Select(p => p.Key).ToList();

        await db.PracticeSessions.Where(s => sessions.Contains(s.Id))
            .ExecuteUpdateAsync(u => u.SetProperty(s => EF.Property<bool>(s, AppDbContext.Pending), false), ct);
        await db.ReviewItems.Where(i => reviews.Contains(i.Id) && EF.Property<DateTime>(i, AppDbContext.StoredAtUtc) <= readAt)
            .ExecuteUpdateAsync(u => u.SetProperty(s => EF.Property<bool>(s, AppDbContext.Pending), false), ct);
        await db.Songs.IgnoreQueryFilters().Where(s => songs.Contains(s.Id) && EF.Property<DateTime>(s, AppDbContext.StoredAtUtc) <= readAt)
            .ExecuteUpdateAsync(u => u.SetProperty(s => EF.Property<bool>(s, AppDbContext.Pending), false), ct);
        await db.Preferences.Where(p => p.OwnerId == Owner && keys.Contains(p.Key) && p.StoredAtUtc <= readAt)
            .ExecuteUpdateAsync(u => u.SetProperty(p => p.Pending, false), ct);
    }

    private async Task<string?> GetLocalAsync(string key, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Preferences.AsNoTracking().Where(p => p.OwnerId == Owner && p.Key == key).Select(p => p.Value).FirstOrDefaultAsync(ct);
    }

    private static async Task SetLocalAsync(AppDbContext db, string key, string? value, CancellationToken ct)
    {
        var existing = await db.Preferences.FindAsync([Owner, key], ct);
        if (value is null)
        {
            if (existing is not null) db.Preferences.Remove(existing);
        }
        else if (existing is null)
        {
            db.Preferences.Add(new Preference { OwnerId = Owner, Key = key, Value = value, UpdatedAtUtc = DateTime.UtcNow });
        }
        else
        {
            existing.Value = value;
        }
        await db.SaveChangesAsync(ct);
    }
}
