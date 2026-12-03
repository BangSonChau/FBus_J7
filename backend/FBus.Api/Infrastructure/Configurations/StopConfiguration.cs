using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FBus.Api.Infrastructure.Configurations;

public sealed class StopConfiguration : IEntityTypeConfiguration<Stop>
{
    public static readonly Guid FptuHcmId = Guid.Parse("11111111-1111-1111-1111-111111111101");
    public static readonly Guid VinhomesId = Guid.Parse("11111111-1111-1111-1111-111111111102");
    public static readonly Guid KtxDhqgId = Guid.Parse("11111111-1111-1111-1111-111111111103");
    public static readonly Guid DhGtvtId = Guid.Parse("11111111-1111-1111-1111-111111111104");

    public void Configure(EntityTypeBuilder<Stop> builder)
    {
        builder.ToTable("stops", t =>
        {
            t.HasCheckConstraint("ck_stops_coordinates_pair", "(latitude IS NULL) = (longitude IS NULL)");
            t.HasCheckConstraint("ck_stops_latitude_range", "latitude IS NULL OR (latitude >= -90 AND latitude <= 90)");
            t.HasCheckConstraint("ck_stops_longitude_range", "longitude IS NULL OR (longitude >= -180 AND longitude <= 180)");
        });

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Code)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(s => s.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(s => s.Address)
            .HasMaxLength(255);

        builder.Property(s => s.IsCampus)
            .HasDefaultValue(false);

        builder.Property(s => s.IsActive)
            .HasDefaultValue(true);

        builder.HasIndex(s => s.Code).IsUnique();

        builder.HasData(
            new Stop
            {
                Id = FptuHcmId,
                Code = "FPTU_HCM",
                Name = "Đại học FPT TP.HCM",
                Address = "Lô E2a-7, Đường D1, Khu Công nghệ cao, TP. Thủ Đức, TP.HCM",
                IsCampus = true,
                IsActive = true
            },
            new Stop
            {
                Id = VinhomesId,
                Code = "VINHOMES",
                Name = "Vinhomes Grand Park",
                Address = "Cổng Vinhomes Grand Park, Nguyễn Xiển, TP. Thủ Đức, TP.HCM",
                IsCampus = false,
                IsActive = true
            },
            new Stop
            {
                Id = KtxDhqgId,
                Code = "KTX_DHQG",
                Name = "KTX ĐHQG TP.HCM",
                Address = "Cổng chính KTX Khu B ĐHQG TP.HCM, TP. Thủ Đức, TP.HCM",
                IsCampus = false,
                IsActive = true
            },
            new Stop
            {
                Id = DhGtvtId,
                Code = "DH_GTVT",
                Name = "ĐH Giao thông Vận tải (Phân hiệu TP.HCM)",
                Address = "450-451 Lê Văn Việt, Tăng Nhơn Phú A, TP. Thủ Đức, TP.HCM",
                IsCampus = false,
                IsActive = true
            });
    }
}
