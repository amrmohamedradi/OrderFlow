using Microsoft.EntityFrameworkCore;
using OrderFlow.NotificationService.Infrastructure.Persistence;
using Testcontainers.MsSql;
using Xunit;

namespace OrderFlow.NotificationService.IntegrationTests.Infrastructure;

public class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public string ConnectionString => _sql.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        await using var db = new NotificationDbContext(
            new DbContextOptionsBuilder<NotificationDbContext>().UseSqlServer(ConnectionString).Options);
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _sql.DisposeAsync().AsTask();
}
