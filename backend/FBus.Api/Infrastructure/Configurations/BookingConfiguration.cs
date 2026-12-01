using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FBus.Api.Infrastructure.Configurations;

public sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("bookings");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.ServiceDate)
            .HasColumnType("date");

        builder.Property(b => b.SlotKey)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(b => b.Direction)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(b => b.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(b => b.BoardedAt)
            .HasColumnType("timestamptz");

        builder.Property(b => b.CancelledAt)
            .HasColumnType("timestamptz");

        builder.Property(b => b.CreatedAt)
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("now()");

        builder.Property(b => b.UpdatedAt)
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("now()");

        builder.HasIndex(b => b.TripId);
        builder.HasIndex(b => b.StudentId);
        builder.HasIndex(b => b.Status);

        builder.HasIndex(b => new { b.StudentId, b.ServiceDate, b.SlotKey, b.Direction })
            .IsUnique()
            .HasFilter("status IN ('CONFIRMED', 'WAITLISTED')")
            .HasDatabaseName("ux_bookings_active_slot");

        // Thứ tự hàng chờ FIFO không trùng trong một chuyến (BR-07, BR-14).
        builder.HasIndex(b => new { b.TripId, b.QueueSeq })
            .IsUnique()
            .HasFilter("queue_seq IS NOT NULL")
            .HasDatabaseName("ux_bookings_trip_queue_seq");

        builder.HasOne(b => b.Trip)
            .WithMany(t => t.Bookings)
            .HasForeignKey(b => b.TripId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.Student)
            .WithMany(u => u.Bookings)
            .HasForeignKey(b => b.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.Checker)
            .WithMany()
            .HasForeignKey(b => b.CheckedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
