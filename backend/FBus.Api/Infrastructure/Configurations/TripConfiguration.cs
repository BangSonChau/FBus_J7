using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FBus.Api.Infrastructure.Configurations;

public sealed class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> builder)
    {
        builder.ToTable("trips", t =>
        {
            t.HasCheckConstraint("ck_trips_capacity_positive", "capacity >= 1");
            t.HasCheckConstraint("ck_trips_available_seats_range", "available_seats >= 0 AND available_seats <= capacity");
            t.HasCheckConstraint("ck_trips_distinct_stops", "origin_stop_id <> destination_stop_id");
        });

        builder.HasKey(t => t.Id);

        builder.Property(t => t.TripCode)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(t => t.ServiceDate)
            .HasColumnType("date");

        builder.Property(t => t.SlotKey)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(t => t.Direction)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(t => t.DepartureTime)
            .HasColumnType("timestamptz");

        builder.Property(t => t.NextQueueSeq)
            .HasDefaultValue(1);

        builder.Property(t => t.VehicleLabel)
            .HasMaxLength(80);

        builder.Property(t => t.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(TripStatus.OPEN);

        builder.Property(t => t.ReminderSentAt)
            .HasColumnType("timestamptz");

        builder.Property(t => t.Version)
            .HasDefaultValue(0);

        builder.Property(t => t.CreatedAt)
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("now()");

        builder.Property(t => t.UpdatedAt)
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("now()");

        builder.HasIndex(t => t.TripCode).IsUnique();
        builder.HasIndex(t => t.ServiceDate);
        builder.HasIndex(t => t.SlotKey);
        builder.HasIndex(t => t.DepartureTime);
        builder.HasIndex(t => new { t.ServiceDate, t.SlotKey, t.Direction, t.VehicleId })
            .IsUnique()
            .HasFilter("status <> 'CANCELLED' AND vehicle_id IS NOT NULL")
            .HasDatabaseName("ux_trips_active_slot_vehicle");

        builder.HasOne(t => t.OriginStop)
            .WithMany()
            .HasForeignKey(t => t.OriginStopId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.DestinationStop)
            .WithMany()
            .HasForeignKey(t => t.DestinationStopId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Vehicle)
            .WithMany(v => v.Trips)
            .HasForeignKey(t => t.VehicleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Creator)
            .WithMany(u => u.CreatedTrips)
            .HasForeignKey(t => t.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
