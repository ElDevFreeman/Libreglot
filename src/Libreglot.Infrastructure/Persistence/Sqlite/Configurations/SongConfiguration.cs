using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Configurations;

internal sealed class SongConfiguration : IEntityTypeConfiguration<Song>
{
    public void Configure(EntityTypeBuilder<Song> builder)
    {
        builder.ToTable("Songs");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.CourseId).HasMaxLength(16);
        builder.Property(s => s.VideoId).HasMaxLength(16);
        builder.Property(s => s.Title).HasMaxLength(256);
        builder.Property(s => s.Artist).HasMaxLength(256);
        builder.Property(s => s.AddedAtUtc)
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(s => s.LastPracticedAtUtc)
            .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

        builder.Ignore(s => s.Completion);
        builder.Ignore(s => s.PassScore);
        builder.Property(s => s.LineScores).HasDefaultValue("");

        builder.Property<string>(AppDbContext.OwnerId).HasMaxLength(AppDbContext.OwnerIdMaxLength).IsRequired().HasDefaultValue("");

        builder.HasIndex(AppDbContext.OwnerId, nameof(Song.CourseId));
        AppDbContext.AddSyncColumns(builder, updatable: true);
        // Deleting keeps a tombstone so the deletion reaches the learner's other devices.
        builder.Property<bool>(AppDbContext.Deleted);
        builder.HasQueryFilter(s => !EF.Property<bool>(s, AppDbContext.Deleted));
    }
}
