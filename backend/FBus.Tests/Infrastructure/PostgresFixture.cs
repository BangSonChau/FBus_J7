using FBus.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace FBus.Tests.Infrastructure;

/// <summary>
/// Một container PostgreSQL 18 thật (đã áp mọi migration) dùng chung cho mọi test trong collection "Postgres" (cần Docker đang chạy).
/// Dùng: [Collection(PostgresCollection.Name)] + nhận PostgresFixture qua constructor.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.Configure(options, ConnectionString);
        return new AppDbContext(options.Options);
    }

    // Áp toàn bộ migration ⇒ test chạy trên đúng schema thật, và CI phát hiện migration hỏng.
    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
