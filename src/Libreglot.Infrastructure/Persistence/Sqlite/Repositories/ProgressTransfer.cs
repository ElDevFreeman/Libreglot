using Libreglot.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Repositories;

internal sealed class ProgressTransfer(IDbContextFactory<AppDbContext> factory) : IProgressTransfer
{
    public async Task TransferAsync(string fromOwnerId, string toOwnerId, CancellationToken ct = default)
    {
        if (fromOwnerId == toOwnerId) return;
        await using var db = await factory.CreateDbContextAsync(ct);
        // Server databases retry dropped connections; a retry has to replay the whole transaction.
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await MoveAsync(db, fromOwnerId, toOwnerId, ct);
        });
    }

    private static async Task MoveAsync(AppDbContext db, string fromOwnerId, string toOwnerId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await db.PracticeSessions
            .Where(s => EF.Property<string>(s, AppDbContext.OwnerId) == fromOwnerId)
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => EF.Property<string>(s, AppDbContext.OwnerId), toOwnerId)
                .SetProperty(s => EF.Property<DateTime>(s, AppDbContext.StoredAtUtc), DateTime.UtcNow), ct);

        // Review items are unique per owner; where both have one, the account's history wins.
        var accountItems = await db.ReviewItems
            .Where(i => EF.Property<string>(i, AppDbContext.OwnerId) == toOwnerId)
            .Select(i => new { i.CourseId, i.Kind, i.Key }).ToListAsync(ct);
        var guestItems = await db.ReviewItems
            .Where(i => EF.Property<string>(i, AppDbContext.OwnerId) == fromOwnerId).ToListAsync(ct);
        foreach (var item in guestItems)
        {
            if (accountItems.Any(a => a.CourseId == item.CourseId && a.Kind == item.Kind && a.Key == item.Key))
                db.ReviewItems.Remove(item);
            else
                db.Entry(item).Property(AppDbContext.OwnerId).CurrentValue = toOwnerId;
        }

        await db.Songs.IgnoreQueryFilters()
            .Where(s => EF.Property<string>(s, AppDbContext.OwnerId) == fromOwnerId)
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => EF.Property<string>(s, AppDbContext.OwnerId), toOwnerId)
                .SetProperty(s => EF.Property<DateTime>(s, AppDbContext.StoredAtUtc), DateTime.UtcNow), ct);

        var existing = await db.Preferences.Where(p => p.OwnerId == toOwnerId).Select(p => p.Key).ToListAsync(ct);
        var moved = await db.Preferences.AsNoTracking()
            .Where(p => p.OwnerId == fromOwnerId && !existing.Contains(p.Key)).ToListAsync(ct);
        db.Preferences.AddRange(moved.Select(p => new Preference { OwnerId = toOwnerId, Key = p.Key, Value = p.Value, UpdatedAtUtc = p.UpdatedAtUtc }));
        await db.SaveChangesAsync(ct);
        await db.Preferences.Where(p => p.OwnerId == fromOwnerId).ExecuteDeleteAsync(ct);

        await tx.CommitAsync(ct);
    }
}
