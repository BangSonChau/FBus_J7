using System.Text.Json.Serialization;
using FBus.Api.BackgroundJobs;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Repositories;
using FBus.Api.Features.Auth.Services;
using FBus.Api.Features.Bookings.Repositories;
using FBus.Api.Features.Bookings.Services;
using FBus.Api.Features.Coordinator.Repositories;
using FBus.Api.Features.Coordinator.Services;
using FBus.Api.Features.Notifications.Repositories;
using FBus.Api.Features.Notifications.Services;
using FBus.Api.Features.Routing.Options;
using FBus.Api.Features.Routing.Repositories;
using FBus.Api.Features.Routing.Services;
using FBus.Api.Features.Stops.Repositories;
using FBus.Api.Features.Stops.Services;
using FBus.Api.Features.Students;
using FBus.Api.Features.Trips.Repositories;
using FBus.Api.Features.Trips.Services;
using FBus.Api.Features.Vehicles.Options;
using FBus.Api.Features.Vehicles.Repositories;
using FBus.Api.Features.Vehicles.Services;
using FBus.Api.Features.Violations.Repositories;
using FBus.Api.Features.Violations.Services;
using FBus.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.FileProviders.Physical;

var builder = WebApplication.CreateBuilder(args);

// backend/FBus.Api/.env (mẫu: .env.example) — cấu hình riêng từng máy, định dạng Khóa=Giá trị đọc được như file INI.
// ExclusionFilters.None: mặc định .NET bỏ qua file bắt đầu bằng dấu chấm.
builder.Configuration.AddIniFile(
    new PhysicalFileProvider(builder.Environment.ContentRootPath, ExclusionFilters.None), ".env",
    optional: true, reloadOnChange: false);

// Logic nghiệp vụ lấy giờ qua TimeProvider (inject) — test thay bằng FakeTimeProvider.
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddDbContext<AppDbContext>(options => AppDbContext.Configure(options,
    builder.Configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("Missing connection string 'ConnectionStrings:Default'.")));

// Features — mỗi tính năng đăng ký Service + Repository ở đây (docs/CONVENTIONS.md §2), vd:
// builder.Services.AddScoped<BookingRepository>(); builder.Services.AddScoped<BookingService>();
builder.Services.AddFBusAuthentication(builder.Configuration);
builder.Services.AddScoped<AuthRepository>();
builder.Services.AddScoped<IGoogleTokenValidator, GoogleTokenValidator>();
builder.Services.AddSingleton<JwtTokenGenerator>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<StopRepository>();
builder.Services.AddScoped<StopService>();
builder.Services.AddScoped<TripRepository>();
builder.Services.AddScoped<TripService>();
builder.Services.AddScoped<WaitlistPromoter>();
builder.Services.AddScoped<BookingRepository>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<NotificationRepository>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<ViolationRepository>();
builder.Services.AddScoped<ViolationService>();
builder.Services.AddScoped<CoordinatorRepository>();
builder.Services.AddScoped<CoordinatorService>();
builder.Services.Configure<OpenRouteServiceOptions>(
    builder.Configuration.GetSection(OpenRouteServiceOptions.SectionName));
builder.Services.AddHttpClient<IRouteProvider, OpenRouteServiceClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddScoped<RoutingRepository>();
builder.Services.AddScoped<RoutingService>();
builder.Services.AddScoped<StudentRepository>();
builder.Services.AddScoped<StudentService>();
builder.Services.AddScoped<VehicleRepository>();
builder.Services.AddScoped<VehicleService>();
builder.Services.AddOptions<FleetOptions>()
    .Bind(builder.Configuration.GetSection(FleetOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddScoped<VehicleSuggestionService>();

// Background jobs (docs/06-PLAN.md §3). Test API tắt bằng BackgroundJobs:Enabled=false để worker không đụng dữ liệu test.
if (builder.Configuration.GetValue("BackgroundJobs:Enabled", true))
{
    builder.Services.AddHostedService<TripLockWorker>();
    builder.Services.AddHostedService<PickupReminderWorker>();
}

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ValidationErrors.ToResponse);
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseMiddleware<ErrorHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous(); // /openapi/v1.json — nguồn để frontend sinh API client
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "FBus API v1")); // /swagger

    // Dev: tự áp migration mới khi chạy API ⇒ git pull + chạy là DB đồng bộ. Prod áp migration riêng, có kiểm soát.
    using var scope = app.Services.CreateScope();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.Migrate();
        var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        await DatabaseSeeder.SeedAsync(db, app.Configuration, timeProvider);
        await DemoScenarioSeeder.SeedAsync(db, app.Configuration, app.Environment.IsDevelopment(), timeProvider);
    }
    catch (Exception ex) // vẫn cho API chạy (Swagger, gen:api) khi chưa bật DB
    {
        app.Logger.LogWarning(ex, "Không áp được migration — đã chạy 'docker compose up -d' chưa?");
    }
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();

// Cho phép WebApplicationFactory<Program> trong FBus.Tests.
public partial class Program;
