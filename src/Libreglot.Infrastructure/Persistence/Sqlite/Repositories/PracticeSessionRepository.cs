using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Repositories;

internal sealed class PracticeSessionRepository(IDbContextFactory<AppDbContext> factory) : IPracticeSessionRepository
{
    public async Task AddAsync(PracticeSession session, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.PracticeSessions.Add(session);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PracticeSession>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PracticeSessions.AsNoTracking().OrderBy(s => s.CompletedAtUtc).ToListAsync(ct);
    }
}
