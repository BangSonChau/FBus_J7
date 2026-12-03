using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FBus.Api.Infrastructure.Configurations;

public sealed class StopRouteConfiguration : IEntityTypeConfiguration<StopRoute>
{
    public void Configure(EntityTypeBuilder<StopRoute> builder)
    {
        builder.ToTable("stop_routes");

        builder.HasKey(sr => sr.StopId);

        builder.Property(sr => sr.Geometry)
            .IsRequired();

        builder.Property(sr => sr.Source)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(sr => sr.ComputedAt)
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("now()");

        builder.HasOne(sr => sr.Stop)
            .WithOne()
            .HasForeignKey<StopRoute>(sr => sr.StopId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
