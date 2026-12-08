using Libreglot.Application.Abstractions;
using Libreglot.Application.Sync;
using Libreglot.Content;
using Libreglot.Infrastructure.Content;
using Libreglot.Infrastructure.Persistence.Sqlite;
using Libreglot.Infrastructure.Persistence.Sqlite.Repositories;
using Libreglot.Infrastructure.Persistence.Sqlite.Sync;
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
        return services.AddInfrastructure(o => o.UseSqlite($"Data Source={databasePath}"));
    }

    /// <param name="database">Picks the provider, e.g. <c>UseSqlite</c> or <c>UseLibreglotPostgres</c> (server hosts).</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, Action<DbContextOptionsBuilder> database)
    {
        services.AddDbContextFactory<AppDbContext>(database);
        // Hosts with several learners (the web) replace IUserContext with a scoped one.
        services.TryAddSingleton<IUserContext, LocalUserContext>();
        services.AddScoped<IPracticeSessionRepository, PracticeSessionRepository>();
        services.AddScoped<IPreferenceStore, SqlitePreferenceStore>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<ISongRepository, SongRepository>();
        services.AddSingleton<IProgressTransfer, ProgressTransfer>();
        services.AddSingleton<LocalChanges>();
        services.AddSingleton<ISyncStore, DeviceSync>();
        services.AddSingleton<IMusicLookup>(_ =>
        {
            // Two tries of a lyrics search (SearchLyricsAsync) must fit in the web's one-minute wait for the API
            // (Web.Client/Program.cs).
            // No cookie jar: MusicLookup sends YouTube's consent cookie itself (as the web's music.js does), and a
            // handler that manages cookies may drop or replace a Cookie header set on the request (Android's).
            var http = new HttpClient(new HttpClientHandler { UseCookies = false }) { Timeout = TimeSpan.FromSeconds(28) };
            // LRCLIB asks clients to identify themselves.
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Libreglot/1.0 (open-source language learning app)");
            http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
            return new MusicLookup(http);
        });

        services.TryAddSingleton<IContentSource, EmbeddedContentSource>();
        services.AddCourseContent();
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
