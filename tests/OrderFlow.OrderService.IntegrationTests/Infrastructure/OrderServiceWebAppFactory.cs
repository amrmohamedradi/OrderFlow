using System.Collections.Concurrent;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using OrderFlow.BuildingBlocks.Contracts.Commands;
using OrderFlow.BuildingBlocks.Contracts.Events;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace OrderFlow.OrderService.IntegrationTests.Infrastructure;

/// <summary>
/// Runs the real OrderService against a real SQL Server and RabbitMQ in throwaway containers.
/// InventoryService and NotificationService are played by <see cref="PlayOtherServices"/>.
/// </summary>
public class OrderServiceWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:3-management")
        .WithUsername("test").WithPassword("test").Build();
    private readonly ConcurrentDictionary<Guid, string> _skuByOrder = new();
    private IBusControl _otherServices = null!;

    public ConcurrentBag<Guid> ReleasedOrders { get; } = [];

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_sql.StartAsync(), _rabbit.StartAsync());

        _otherServices = Bus.Factory.CreateUsingRabbitMq(cfg =>
        {
            cfg.Host(_rabbit.Hostname, _rabbit.GetMappedPublicPort(5672), "/", h =>
            {
                h.Username("test");
                h.Password("test");
            });
            cfg.ReceiveEndpoint("test-other-services", PlayOtherServices);
        });
        await _otherServices.StartAsync();

        using var client = CreateClient();
        for (var i = 0; i < 30 && !(await client.GetAsync("/health/ready")).IsSuccessStatusCode; i++)
            await Task.Delay(500);
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _otherServices.StopAsync();
        await Task.WhenAll(_sql.DisposeAsync().AsTask(), _rabbit.DisposeAsync().AsTask());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", _sql.GetConnectionString());
        builder.UseSetting("RabbitMQ:Host", _rabbit.Hostname);
        builder.UseSetting("RabbitMQ:Port", _rabbit.GetMappedPublicPort(5672).ToString());
        builder.UseSetting("RabbitMQ:Username", "test");
        builder.UseSetting("RabbitMQ:Password", "test");
    }

    /// <summary>The SKU picks the scenario. TEST-PENDING gets no answer, so the order stays Pending.</summary>
    private void PlayOtherServices(IReceiveEndpointConfigurator endpoint)
    {
        endpoint.Handler<ReserveStock>(async context =>
        {
            var (orderId, sku, _) = context.Message;
            _skuByOrder[orderId] = sku;
            if (sku == "TEST-NO-STOCK")
                await context.Publish(new StockRejectedEvent(orderId, "Out of stock."));
            else if (sku != "TEST-PENDING")
                await context.Publish(new StockReservedEvent(orderId));
        });

        endpoint.Handler<SendOrderNotification>(async context =>
        {
            var orderId = context.Message.OrderId;
            if (_skuByOrder[orderId] == "TEST-NO-EMAIL")
                await context.Publish(new NotificationFailedEvent(orderId));
            else
                await context.Publish(new NotificationSentEvent(orderId, Guid.NewGuid(), DateTime.UtcNow));
        });

        endpoint.Handler<ReleaseStock>(context =>
        {
            ReleasedOrders.Add(context.Message.OrderId);
            return Task.CompletedTask;
        });
    }
}
