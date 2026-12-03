using Libreglot.Infrastructure.Persistence.Sqlite;
using Libreglot.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Application.Tests.Persistence;

/// <summary>A migrated, throw-away database for a test.</summary>
public abstract class TestDatabase : IDbContextFactory<AppDbContext>, IAsyncDisposable
{
    private DbContextOptions<AppDbContext> _options = default!;

    public AppDbContext CreateDbContext() => new(_options);

    public static async Task<TestDatabase> CreateAsync(bool postgres)
    {
        TestDatabase db = postgres ? new PostgresDatabase() : new SqliteDatabase();
        db._options = db.CreateOptions();
        await using var context = db.CreateDbContext();
        await context.Database.MigrateAsync();
        return db;
    }

    protected abstract DbContextOptions<AppDbContext> CreateOptions();

    public abstract ValueTask DisposeAsync();

    private sealed class SqliteDatabase : TestDatabase
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"libreglot-test-{Guid.NewGuid():N}.db");

        protected override DbContextOptions<AppDbContext> CreateOptions() =>
            new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_path};Pooling=False").Options;

        public override ValueTask DisposeAsync()
        {
            File.Delete(_path);
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>
    /// A real PostgreSQL, when <c>LIBREGLOT_TEST_POSTGRES</c> holds a connection string to a server where the user may
    /// create databases (e.g. <c>Host=localhost;Username=postgres</c>). Each test gets a fresh database.
    /// </summary>
    private sealed class PostgresDatabase : TestDatabase
    {
        private readonly string _database = $"libreglot_test_{Guid.NewGuid():N}";

        protected override DbContextOptions<AppDbContext> CreateOptions()
        {
            Skip.IfNot(PostgresAvailable, "Set LIBREGLOT_TEST_POSTGRES to run the PostgreSQL tests.");
            var builder = new DbContextOptionsBuilder<AppDbContext>();
            builder.UseLibreglotPostgres($"{PostgresServer};Database={_database};Pooling=False");
            return builder.Options;
        }

        public override async ValueTask DisposeAsync()
        {
            await using var db = CreateDbContext();
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static readonly string? PostgresServer = Environment.GetEnvironmentVariable("LIBREGLOT_TEST_POSTGRES");

    public static bool PostgresAvailable => !string.IsNullOrWhiteSpace(PostgresServer);
}
