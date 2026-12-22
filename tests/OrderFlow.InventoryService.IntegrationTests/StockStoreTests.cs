using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using OrderFlow.InventoryService.API.Data;
using Testcontainers.MsSql;
using Xunit;

namespace OrderFlow.InventoryService.IntegrationTests;

public class StockStoreTests : IAsyncLifetime
{
    // Seeded with 3 in stock.
    private const string Sku = "CONSOLE";

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        await using var db = CreateDb();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _sql.DisposeAsync().AsTask();

    [Fact]
    public async Task Stock_ShouldNeverBeOversold_AndShouldBeReleasedOnlyOnce()
    {
        // 20 orders race for 3 items.
        var orders = Enumerable.Range(0, 20).Select(_ => Guid.NewGuid()).ToList();
        var results = await Task.WhenAll(orders.Select(id => ReserveAsync(id, 1)));

        results.Count(x => x is null).Should().Be(3);
        results.Where(x => x is not null).Should().OnlyContain(x => x == "Out of stock.");
        (await AvailableAsync()).Should().Be(0);

        // The same message delivered twice does not take or return stock twice.
        var winner = orders[Array.IndexOf(results, null)];
        (await ReserveAsync(winner, 1)).Should().BeNull();
        (await AvailableAsync()).Should().Be(0);

        await ReleaseAsync(winner);
        await ReleaseAsync(winner);
        (await AvailableAsync()).Should().Be(1);

        (await ReserveAsync(Guid.NewGuid(), 2)).Should().Be("Not enough stock: 2 ordered, 1 left.");
        (await ReserveAsync(Guid.NewGuid(), 1, "NOPE")).Should().Be("This product does not exist.");

        // An order that never reserved anything has nothing to give back.
        await ReleaseAsync(Guid.NewGuid());
        (await AvailableAsync()).Should().Be(1);
    }

    private Task<string?> ReserveAsync(Guid orderId, int quantity, string sku = Sku) =>
        InTransactionAsync(store => store.ReserveAsync(orderId, sku, quantity, CancellationToken.None));

    private Task ReleaseAsync(Guid orderId) =>
        InTransactionAsync<object?>(async store =>
        {
            await store.ReleaseAsync(orderId, CancellationToken.None);
            return null;
        });

    // Same as in production, where the consumer outbox opens the transaction.
    private async Task<T> InTransactionAsync<T>(Func<StockStore, Task<T>> action)
    {
        await using var db = CreateDb();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var result = await action(new StockStore(db));
        await transaction.CommitAsync();
        return result;
    }

    private async Task<int> AvailableAsync()
    {
        await using var db = CreateDb();
        return (await db.Products.AsNoTracking().SingleAsync(x => x.Sku == Sku)).Available;
    }

    private InventoryDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(_sql.GetConnectionString()).Options);
}
