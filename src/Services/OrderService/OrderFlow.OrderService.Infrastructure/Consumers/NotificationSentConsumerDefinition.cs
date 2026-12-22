using MassTransit;
using OrderFlow.OrderService.Application.Consumers;
using OrderFlow.OrderService.Infrastructure.Persistence;

namespace OrderFlow.OrderService.Infrastructure.Consumers;

public class NotificationSentConsumerDefinition : ConsumerDefinition<NotificationSentConsumer>
{
    public NotificationSentConsumerDefinition()
    {
        EndpointName = "order-notification-sent";
    }

    protected override void ConfigureConsumer(
        IReceiveEndpointConfigurator endpointConfigurator,
        IConsumerConfigurator<NotificationSentConsumer> consumerConfigurator,
        IRegistrationContext context)
    {
        endpointConfigurator.UseMessageRetry(r => r.Intervals(500, 2000, 5000));
        endpointConfigurator.UseEntityFrameworkOutbox<OrderDbContext>(context);
    }
}
