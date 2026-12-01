using Libreglot.Application.Abstractions;
using Libreglot.Infrastructure.Persistence.InMemory;
using Libreglot.Infrastructure.Persistence.Lessons;
using Libreglot.Infrastructure.Persistence.Sqlite;
using Libreglot.Infrastructure.Persistence.Sqlite.Repositories;
using Libreglot.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libreglot.Infrastructure;

public static class DependencyInjection
{
    /// <param name="databasePath">Full path of the SQLite file. Each host decides where it lives.</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        services.AddDbContextFactory<AppDbContext>(o => o.UseSqlite($"Data Source={databasePath}"));
        services.AddSingleton<IPracticeSessionRepository, PracticeSessionRepository>();

        services.AddSingleton<IRandomizer, DefaultRandomizer>();
        services.AddSingleton<ILessonRepository, EmbeddedLessonRepository>();
        services.AddSingleton<IIrregularVerbRepository, InMemoryIrregularVerbRepository>();
        services.AddSingleton<IVocabularyRepository, InMemoryVocabularyRepository>();
        services.AddSingleton<IDictationRepository, InMemoryDictationRepository>();
        services.AddSingleton<ISentenceRepository, InMemorySentenceRepository>();
        return services;
    }

    /// <summary>Creates the database or applies pending migrations. Call once at startup.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        var factory = services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Database.MigrateAsync(ct);
    }
}
