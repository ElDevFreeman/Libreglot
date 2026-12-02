using Libreglot.Application.Abstractions;
using Libreglot.Infrastructure.Content;
using Libreglot.Infrastructure.Persistence.Sqlite;
using Libreglot.Infrastructure.Persistence.Sqlite.Repositories;
using Libreglot.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libreglot.Infrastructure;

public static class DependencyInjection
{
    /// <param name="databasePath">Full path of the SQLite file. Each host decides where it lives.</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        services.AddDbContextFactory<AppDbContext>(o => o.UseSqlite($"Data Source={databasePath}"));
        // Hosts with several learners (the web) replace IUserContext with a scoped one.
        services.TryAddSingleton<IUserContext, LocalUserContext>();
        services.AddScoped<IPracticeSessionRepository, PracticeSessionRepository>();
        services.AddScoped<IPreferenceStore, SqlitePreferenceStore>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<ISongRepository, SongRepository>();
        services.AddSingleton<IProgressTransfer, ProgressTransfer>();
        services.AddSingleton<IMusicLookup>(_ =>
        {
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            // LRCLIB asks clients to identify themselves.
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Libreglot/1.0 (open-source language learning app)");
            http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
            return new MusicLookup(http);
        });

        services.AddSingleton<IRandomizer, DefaultRandomizer>();
        services.AddSingleton<ContentStore>();
        services.AddSingleton<ICourseCatalog, ContentCourseCatalog>();
        services.AddSingleton<ILessonRepository, ContentLessonRepository>();
        services.AddSingleton<IIrregularVerbRepository, ContentIrregularVerbRepository>();
        services.AddSingleton<IVocabularyRepository, ContentVocabularyRepository>();
        services.AddSingleton<IDictationRepository, ContentDictationRepository>();
        services.AddSingleton<ISentenceRepository, ContentSentenceRepository>();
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
