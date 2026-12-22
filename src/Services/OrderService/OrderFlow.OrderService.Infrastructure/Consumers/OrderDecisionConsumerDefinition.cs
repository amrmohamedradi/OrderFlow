using MassTransit;
using OrderFlow.OrderService.Application.Consumers;
using OrderFlow.OrderService.Infrastructure.Persistence;

namespace OrderFlow.OrderService.Infrastructure.Consumers;

public class OrderDecisionConsumerDefinition : ConsumerDefinition<OrderDecisionConsumer>
{
    public OrderDecisionConsumerDefinition()
    {
        EndpointName = "order-decision";
    }

    protected override void ConfigureConsumer(
        IReceiveEndpointConfigurator endpointConfigurator,
        IConsumerConfigurator<OrderDecisionConsumer> consumerConfigurator,
        IRegistrationContext context)
    {
        endpointConfigurator.UseMessageRetry(r => r.Intervals(500, 2000, 5000));
        endpointConfigurator.UseEntityFrameworkOutbox<OrderDbContext>(context);
    }
}
