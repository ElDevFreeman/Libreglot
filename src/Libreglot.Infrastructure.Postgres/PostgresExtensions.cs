using Libreglot.Infrastructure.Persistence.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Libreglot.Infrastructure.Postgres;

public static class PostgresExtensions
{
    /// <summary>
    /// PostgreSQL with the migrations of this assembly. On Supabase use the session pooler's connection string
    /// (port 5432): the direct host is IPv6-only, and the transaction pooler (6543) doesn't keep prepared statements.
    /// </summary>
    public static DbContextOptionsBuilder UseLibreglotPostgres(this DbContextOptionsBuilder options, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return options.UseNpgsql(connectionString, Configure);
    }

    internal static void Configure(NpgsqlDbContextOptionsBuilder npgsql) => npgsql
        .MigrationsAssembly(typeof(PostgresExtensions).Assembly.GetName().Name)
        .MigrationsHistoryTable("__EFMigrationsHistory", AppDbContext.PostgresSchema)
        .EnableRetryOnFailure();
}

/// <summary>Used only by <c>dotnet ef</c> to create the PostgreSQL migrations; it never connects.</summary>
internal sealed class DesignTimePostgresFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=libreglot_design", PostgresExtensions.Configure).Options);
}
