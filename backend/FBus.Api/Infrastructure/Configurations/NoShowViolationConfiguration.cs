using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FBus.Api.Infrastructure.Configurations;

public sealed class NoShowViolationConfiguration : IEntityTypeConfiguration<NoShowViolation>
{
    public void Configure(EntityTypeBuilder<NoShowViolation> builder)
    {
        builder.ToTable("no_show_violations");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.OccurredAt)
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("now()");

        // Mỗi vé NO_SHOW chỉ sinh tối đa 1 bản ghi vi phạm (04-DATA-DICTIONARY §2.5).
        builder.HasIndex(v => v.BookingId).IsUnique();
        builder.HasIndex(v => v.StudentId);
        builder.HasIndex(v => v.OccurredAt);

        builder.HasOne(v => v.Student)
            .WithMany()
            .HasForeignKey(v => v.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(v => v.Booking)
            .WithMany()
            .HasForeignKey(v => v.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(v => v.Trip)
            .WithMany()
            .HasForeignKey(v => v.TripId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
