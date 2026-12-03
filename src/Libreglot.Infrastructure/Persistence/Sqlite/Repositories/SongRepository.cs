using Libreglot.Application.Abstractions;
using Libreglot.Application.Sync;
using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Repositories;

internal sealed class SongRepository(IDbContextFactory<AppDbContext> factory, IUserContext user, LocalChanges changes) : ISongRepository
{
    public async Task<IReadOnlyList<Song>> GetByCourseAsync(string courseId, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Songs.AsNoTracking()
            .Where(s => EF.Property<string>(s, AppDbContext.OwnerId) == owner && s.CourseId == courseId)
            .ToListAsync(ct);
    }

    public async Task<Song?> GetAsync(Guid id, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Songs.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id && EF.Property<string>(s, AppDbContext.OwnerId) == owner, ct);
    }

    public async Task SaveAsync(Song song, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        // Tombstones count too: saving a deleted song brings it back.
        if (await db.Songs.IgnoreQueryFilters().AnyAsync(s => s.Id == song.Id, ct))
        {
            if (!await db.Songs.IgnoreQueryFilters().AnyAsync(s => s.Id == song.Id && EF.Property<string>(s, AppDbContext.OwnerId) == owner, ct)) return;
            db.Songs.Update(song);
            db.Entry(song).Property(AppDbContext.OwnerId).IsModified = false;
        }
        else
        {
            db.Songs.Add(song);
            db.Entry(song).Property(AppDbContext.OwnerId).CurrentValue = owner;
        }
        db.Entry(song).Property(AppDbContext.UpdatedAtUtc).CurrentValue = DateTime.UtcNow;
        db.Entry(song).Property(AppDbContext.Pending).CurrentValue = true;
        await db.SaveChangesAsync(ct);
        changes.Notify();
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        var now = DateTime.UtcNow;
        await db.Songs.Where(s => s.Id == id && EF.Property<string>(s, AppDbContext.OwnerId) == owner)
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => EF.Property<bool>(s, AppDbContext.Deleted), true)
                .SetProperty(s => EF.Property<DateTime>(s, AppDbContext.UpdatedAtUtc), now)
                .SetProperty(s => EF.Property<DateTime>(s, AppDbContext.StoredAtUtc), now)
                .SetProperty(s => EF.Property<bool>(s, AppDbContext.Pending), true), ct);
        changes.Notify();
    }
}
