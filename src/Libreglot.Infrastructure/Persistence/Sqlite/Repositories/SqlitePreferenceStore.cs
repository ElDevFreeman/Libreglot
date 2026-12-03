using Libreglot.Application.Abstractions;
using Libreglot.Application.Sync;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Repositories;

internal sealed class SqlitePreferenceStore(IDbContextFactory<AppDbContext> factory, IUserContext user, LocalChanges changes) : IPreferenceStore
{
    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Preferences.AsNoTracking()
            .Where(p => p.OwnerId == owner && p.Key == key).Select(p => p.Value).FirstOrDefaultAsync(ct);
    }

    public async Task SetAsync(string key, string value, CancellationToken ct = default)
    {
        var owner = await user.GetOwnerIdAsync(ct);
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.Preferences.FindAsync([owner, key], ct);
        if (existing is null)
            db.Preferences.Add(existing = new Preference { OwnerId = owner, Key = key, Value = value });
        else if (existing.Value == value)
            return;
        else
            existing.Value = value;
        existing.UpdatedAtUtc = DateTime.UtcNow;
        existing.Pending = true;
        await db.SaveChangesAsync(ct);
        changes.Notify();
    }
}
