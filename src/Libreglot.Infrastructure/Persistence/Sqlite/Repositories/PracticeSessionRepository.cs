using Libreglot.Application.Abstractions;
using Libreglot.Application.Sync;
using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Repositories;

internal sealed class PracticeSessionRepository(IDbContextFactory<AppDbContext> factory, IUserContext user, LocalChanges changes) : IPracticeSessionRepository
{
    public async Task AddAsync(PracticeSession session, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        db.PracticeSessions.Add(session);
        db.Entry(session).Property(AppDbContext.OwnerId).CurrentValue = owner;
        db.Entry(session).Property(AppDbContext.Pending).CurrentValue = true;
        await db.SaveChangesAsync(ct);
        changes.Notify();
    }

    public async Task<IReadOnlyList<PracticeSession>> GetByCourseAsync(string courseId, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PracticeSessions.AsNoTracking()
            .Where(s => EF.Property<string>(s, AppDbContext.OwnerId) == owner && s.CourseId == courseId)
            .OrderBy(s => s.CompletedAtUtc).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PracticeSession>> GetAllAsync(CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PracticeSessions.AsNoTracking()
            .Where(s => EF.Property<string>(s, AppDbContext.OwnerId) == owner)
            .OrderBy(s => s.CompletedAtUtc).ToListAsync(ct);
    }
}
