using Libreglot.Application.Abstractions;
using Libreglot.Application.Sync;
using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Repositories;

internal sealed class ReviewRepository(IDbContextFactory<AppDbContext> factory, IUserContext user, LocalChanges changes) : IReviewRepository
{
    public async Task<IReadOnlyList<ReviewItem>> GetByCourseAsync(string courseId, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ReviewItems.AsNoTracking()
            .Where(i => EF.Property<string>(i, AppDbContext.OwnerId) == owner && i.CourseId == courseId)
            .ToListAsync(ct);
    }

    public async Task<ReviewItem?> FindAsync(string courseId, ReviewKind kind, string key, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ReviewItems.AsNoTracking()
            .FirstOrDefaultAsync(i => EF.Property<string>(i, AppDbContext.OwnerId) == owner
                                      && i.CourseId == courseId && i.Kind == kind && i.Key == key, ct);
    }

    public async Task SaveAsync(ReviewItem item, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.ReviewItems.AnyAsync(i => i.Id == item.Id && EF.Property<string>(i, AppDbContext.OwnerId) == owner, ct);
        if (exists)
        {
            db.ReviewItems.Update(item);
            // The owner is a shadow column the detached item doesn't carry; never overwrite it.
            db.Entry(item).Property(AppDbContext.OwnerId).IsModified = false;
        }
        else
        {
            db.ReviewItems.Add(item);
            db.Entry(item).Property(AppDbContext.OwnerId).CurrentValue = owner;
        }
        db.Entry(item).Property(AppDbContext.UpdatedAtUtc).CurrentValue = DateTime.UtcNow;
        db.Entry(item).Property(AppDbContext.Pending).CurrentValue = true;
        await db.SaveChangesAsync(ct);
        changes.Notify();
    }
}
