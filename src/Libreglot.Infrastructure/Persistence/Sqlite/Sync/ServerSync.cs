using Libreglot.Application.Sync;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Sync;

/// <summary>The server's side of <c>POST /sync</c>: stores what a device sent and returns what it is missing.</summary>
public sealed class ServerSync(IDbContextFactory<AppDbContext> factory, TimeProvider clock)
{
    /// <summary>
    /// Rows written by a request that was still running while this one read are stamped a little earlier than its
    /// cursor; going back this far sends them next time instead of losing them. Repeats are harmless.
    /// </summary>
    private static readonly TimeSpan Overlap = TimeSpan.FromMinutes(1);

    public async Task<SyncResponse> SyncAsync(string owner, SyncRequest request, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        var started = clock.GetUtcNow().UtcDateTime;
        await using var db = await factory.CreateDbContextAsync(ct);

        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await SyncRows.ApplyAsync(db, owner, request.Changes, latest: started, ct);
            await tx.CommitAsync(ct);
        });

        db.ChangeTracker.Clear();
        var changes = await SyncRows.ReadAsync(db, owner, request.Since, pendingOnly: false, ct);
        // Older apps would store the songs without lyrics; they keep the ones they have.
        if (request.Version < SyncRequest.LyricsOnDevices) changes = changes with { Songs = [] };
        return new SyncResponse(started - Overlap, changes);
    }

    /// <summary>Deletes everything the account stored on the server (its deletion, see <c>DELETE /account</c>).</summary>
    public async Task DeleteAsync(string owner, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.PracticeSessions.Where(s => EF.Property<string>(s, AppDbContext.OwnerId) == owner).ExecuteDeleteAsync(ct);
            await db.ReviewItems.Where(i => EF.Property<string>(i, AppDbContext.OwnerId) == owner).ExecuteDeleteAsync(ct);
            await db.Songs.IgnoreQueryFilters().Where(s => EF.Property<string>(s, AppDbContext.OwnerId) == owner).ExecuteDeleteAsync(ct);
            await db.Preferences.Where(p => p.OwnerId == owner).ExecuteDeleteAsync(ct);
            await tx.CommitAsync(ct);
        });
    }
}
