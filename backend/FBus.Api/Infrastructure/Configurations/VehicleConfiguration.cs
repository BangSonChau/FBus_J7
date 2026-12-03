using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FBus.Api.Infrastructure.Configurations;

public sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("vehicles", t =>
        {
            t.HasCheckConstraint("ck_vehicles_capacity_positive", "capacity >= 1");
        });

        builder.HasKey(v => v.Id);

        builder.Property(v => v.Name)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(v => v.LicensePlate)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(v => v.Color)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(v => v.IsActive)
            .HasDefaultValue(true);

        builder.Property(v => v.CreatedAt)
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("now()");

        builder.Property(v => v.UpdatedAt)
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("now()");

        builder.HasIndex(v => v.LicensePlate)
            .IsUnique()
            .HasDatabaseName("ux_vehicles_license_plate");

        builder.HasIndex(v => v.AssignedStopId);

        builder.HasOne(v => v.AssignedStop)
            .WithMany()
            .HasForeignKey(v => v.AssignedStopId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
