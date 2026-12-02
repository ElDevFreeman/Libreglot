using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>Shadow column with the learner who owns a row (see <see cref="Application.Abstractions.IUserContext"/>).</summary>
    internal const string OwnerId = nameof(OwnerId);

    internal const int OwnerIdMaxLength = 64;

    public DbSet<PracticeSession> PracticeSessions => Set<PracticeSession>();
    public DbSet<Preference> Preferences => Set<Preference>();
    public DbSet<ReviewItem> ReviewItems => Set<ReviewItem>();
    public DbSet<Song> Songs => Set<Song>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.Entity<Preference>(b =>
        {
            b.ToTable("Preferences");
            b.HasKey(p => new { p.OwnerId, p.Key });
            b.Property(p => p.OwnerId).HasMaxLength(OwnerIdMaxLength);
            b.Property(p => p.Key).HasMaxLength(64);
            b.Property(p => p.Value).HasMaxLength(1024);
        });
    }
}

public sealed class Preference
{
    public string OwnerId { get; set; } = "";
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}
