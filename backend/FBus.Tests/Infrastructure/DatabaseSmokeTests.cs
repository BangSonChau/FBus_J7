using Microsoft.EntityFrameworkCore;

namespace FBus.Tests.Infrastructure;

[Collection(PostgresCollection.Name)]
public class DatabaseSmokeTests(PostgresFixture db)
{
    [Fact]
    public async Task AppDbContext_RealPostgres16_CanConnect()
    {
        await using var context = db.CreateDbContext();

        Assert.True(await context.Database.CanConnectAsync());
        var version = await context.Database.SqlQueryRaw<string>("SELECT current_setting('server_version') AS \"Value\"").ToListAsync();
        Assert.StartsWith("16.", version.Single());
    }
}
