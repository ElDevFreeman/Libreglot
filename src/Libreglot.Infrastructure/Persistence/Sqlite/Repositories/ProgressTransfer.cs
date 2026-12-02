using Libreglot.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Repositories;

internal sealed class ProgressTransfer(IDbContextFactory<AppDbContext> factory) : IProgressTransfer
{
    public async Task TransferAsync(string fromOwnerId, string toOwnerId, CancellationToken ct = default)
    {
        if (fromOwnerId == toOwnerId) return;
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await db.PracticeSessions
            .Where(s => EF.Property<string>(s, AppDbContext.OwnerId) == fromOwnerId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => EF.Property<string>(s, AppDbContext.OwnerId), toOwnerId), ct);

        var existing = await db.Preferences.Where(p => p.OwnerId == toOwnerId).Select(p => p.Key).ToListAsync(ct);
        var moved = await db.Preferences.AsNoTracking()
            .Where(p => p.OwnerId == fromOwnerId && !existing.Contains(p.Key)).ToListAsync(ct);
        db.Preferences.AddRange(moved.Select(p => new Preference { OwnerId = toOwnerId, Key = p.Key, Value = p.Value }));
        await db.SaveChangesAsync(ct);
        await db.Preferences.Where(p => p.OwnerId == fromOwnerId).ExecuteDeleteAsync(ct);

        await tx.CommitAsync(ct);
    }
}
