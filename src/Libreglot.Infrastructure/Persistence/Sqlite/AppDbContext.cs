using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Infrastructure.Persistence.Sqlite;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<PracticeSession> PracticeSessions => Set<PracticeSession>();
    public DbSet<Preference> Preferences => Set<Preference>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.Entity<Preference>(b =>
        {
            b.ToTable("Preferences");
            b.HasKey(p => p.Key);
            b.Property(p => p.Key).HasMaxLength(64);
            b.Property(p => p.Value).HasMaxLength(1024);
        });
    }
}

public sealed class Preference
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}
