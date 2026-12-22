using MassTransit;
using OrderFlow.BuildingBlocks.Contracts.Commands;
using OrderFlow.BuildingBlocks.Contracts.Events;
using OrderFlow.InventoryService.API.Data;

namespace OrderFlow.InventoryService.API.Consumers;

public class StockConsumer : IConsumer<ReserveStock>, IConsumer<ReleaseStock>
{
    private readonly StockStore _stock;
    private readonly ILogger<StockConsumer> _logger;

    public StockConsumer(StockStore stock, ILogger<StockConsumer> logger)
    {
        _stock = stock;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ReserveStock> context)
    {
        var (orderId, sku, quantity) = context.Message;
        var rejection = await _stock.ReserveAsync(orderId, sku, quantity, context.CancellationToken);

        if (rejection is null)
            await context.Publish(new StockReservedEvent(orderId));
        else
            await context.Publish(new StockRejectedEvent(orderId, rejection));

        _logger.LogInformation(
            "Stock for order {OrderId}: {Outcome}", orderId, rejection ?? "reserved");
    }

    public async Task Consume(ConsumeContext<ReleaseStock> context)
    {
        await _stock.ReleaseAsync(context.Message.OrderId, context.CancellationToken);
        _logger.LogInformation("Stock released for order {OrderId}", context.Message.OrderId);
    }
}

public class StockConsumerDefinition : ConsumerDefinition<StockConsumer>
{
    public StockConsumerDefinition()
    {
        EndpointName = "inventory-stock";
    }

    protected override void ConfigureConsumer(
        IReceiveEndpointConfigurator endpointConfigurator,
        IConsumerConfigurator<StockConsumer> consumerConfigurator,
        IRegistrationContext context)
    {
        endpointConfigurator.UseMessageRetry(r => r.Intervals(500, 2000, 5000));
        endpointConfigurator.UseEntityFrameworkOutbox<InventoryDbContext>(context);
    }
}
