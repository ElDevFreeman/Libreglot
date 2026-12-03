using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Configurations;

internal sealed class PracticeSessionConfiguration : IEntityTypeConfiguration<PracticeSession>
{
    public void Configure(EntityTypeBuilder<PracticeSession> builder)
    {
        builder.ToTable("PracticeSessions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.CourseId).HasMaxLength(16);
        builder.Property(s => s.Activity).HasConversion<string>().HasMaxLength(32);
        builder.Property(s => s.CompletedAtUtc)
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        builder.Ignore(s => s.Accuracy);

        builder.Property<string>(AppDbContext.OwnerId).HasMaxLength(AppDbContext.OwnerIdMaxLength).IsRequired().HasDefaultValue("");

        builder.HasIndex(AppDbContext.OwnerId, nameof(PracticeSession.CourseId), nameof(PracticeSession.CompletedAtUtc));
        AppDbContext.AddSyncColumns(builder, updatable: false);
    }
}
