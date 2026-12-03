using Libreglot.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Libreglot.Infrastructure.Persistence.Sqlite.Configurations;

internal sealed class ReviewItemConfiguration : IEntityTypeConfiguration<ReviewItem>
{
    public void Configure(EntityTypeBuilder<ReviewItem> builder)
    {
        builder.ToTable("ReviewItems");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.CourseId).HasMaxLength(16);
        builder.Property(i => i.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(i => i.Key).HasMaxLength(512);
        builder.Property(i => i.DueAtUtc)
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(i => i.LastReviewedAtUtc)
            .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

        builder.Ignore(i => i.IsMastered);

        builder.Property<string>(AppDbContext.OwnerId).HasMaxLength(AppDbContext.OwnerIdMaxLength).IsRequired().HasDefaultValue("");

        builder.HasIndex(AppDbContext.OwnerId, nameof(ReviewItem.CourseId), nameof(ReviewItem.Kind), nameof(ReviewItem.Key)).IsUnique();
        AppDbContext.AddSyncColumns(builder, updatable: true);
    }
}
