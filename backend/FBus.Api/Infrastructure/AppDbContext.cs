using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // DbSet<...> được thêm bởi issue schema (#4). Cấu hình entity đặt trong Infrastructure/Configurations/*.cs (IEntityTypeConfiguration).
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

    /// <summary>Cấu hình dùng chung cho app và test: Npgsql + tên bảng/cột snake_case.</summary>
    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
}
