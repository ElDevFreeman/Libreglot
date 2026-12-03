using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>Shadow column with the learner who owns a row (see <see cref="Application.Abstractions.IUserContext"/>).</summary>
    internal const string OwnerId = nameof(OwnerId);

    internal const int OwnerIdMaxLength = 64;

    // Sync bookkeeping (shadow columns, see Application.Sync). UpdatedAtUtc: when the learner last changed the row,
    // on whichever device; decides which copy wins. StoredAtUtc: when this database last wrote it; the server's
    // sync cursor. Pending: changed on this device and not yet sent to the server. Deleted: a song tombstone.
    internal const string UpdatedAtUtc = nameof(UpdatedAtUtc);
    internal const string StoredAtUtc = nameof(StoredAtUtc);
    internal const string Pending = nameof(Pending);
    internal const string Deleted = nameof(Deleted);

    /// <summary>
    /// Schema of the tables on PostgreSQL. Supabase publishes <c>public</c> through its Data API, so the app's tables
    /// live elsewhere and are reachable only through our own API. SQLite has no schemas.
    /// </summary>
    public const string PostgresSchema = "libreglot";

    private const string NpgsqlProvider = "Npgsql.EntityFrameworkCore.PostgreSQL";

    public DbSet<PracticeSession> PracticeSessions => Set<PracticeSession>();
    public DbSet<Preference> Preferences => Set<Preference>();
    public DbSet<ReviewItem> ReviewItems => Set<ReviewItem>();
    public DbSet<Song> Songs => Set<Song>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (Database.ProviderName == NpgsqlProvider) modelBuilder.HasDefaultSchema(PostgresSchema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.Entity<Preference>(b =>
        {
            b.ToTable("Preferences");
            b.HasKey(p => new { p.OwnerId, p.Key });
            b.Property(p => p.OwnerId).HasMaxLength(OwnerIdMaxLength);
            b.Property(p => p.Key).HasMaxLength(64);
            b.Property(p => p.Value).HasMaxLength(1024);
            b.Property(p => p.UpdatedAtUtc).HasConversion(UtcConverter);
            b.Property(p => p.StoredAtUtc).HasConversion(UtcConverter);
            b.HasIndex(p => new { p.OwnerId, p.StoredAtUtc });
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampStored();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        StampStored();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    private void StampStored()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is EntityState.Added or EntityState.Modified && entry.Metadata.FindProperty(StoredAtUtc) is not null)
                entry.Property(StoredAtUtc).CurrentValue = now;
        }
    }

    internal static readonly Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime> UtcConverter =
        new(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    /// <summary>The sync columns every synced entity has.</summary>
    internal static void AddSyncColumns<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> builder, bool updatable)
        where T : class
    {
        if (updatable) builder.Property<DateTime>(UpdatedAtUtc).HasConversion(UtcConverter);
        builder.Property<DateTime>(StoredAtUtc).HasConversion(UtcConverter);
        builder.Property<bool>(Pending);
        builder.HasIndex(OwnerId, StoredAtUtc);
    }
}

public sealed class Preference
{
    public string OwnerId { get; set; } = "";
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";

    /// <summary>When the learner last changed it (see <see cref="AppDbContext.UpdatedAtUtc"/>).</summary>
    public DateTime UpdatedAtUtc { get; set; }

    public DateTime StoredAtUtc { get; set; }
    public bool Pending { get; set; }
}
