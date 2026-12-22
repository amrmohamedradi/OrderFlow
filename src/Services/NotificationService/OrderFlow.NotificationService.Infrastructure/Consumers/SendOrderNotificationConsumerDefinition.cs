using MassTransit;
using OrderFlow.NotificationService.Infrastructure.Persistence;

namespace OrderFlow.NotificationService.Infrastructure.Consumers;

public class SendOrderNotificationConsumerDefinition : ConsumerDefinition<OrderFlow.NotificationService.Application.Consumers.SendOrderNotificationConsumer>
{
    public SendOrderNotificationConsumerDefinition()
    {
        EndpointName = "notification-send";
    }

    protected override void ConfigureConsumer(
    IReceiveEndpointConfigurator endpointConfigurator,
    IConsumerConfigurator<OrderFlow.NotificationService.Application.Consumers.SendOrderNotificationConsumer> consumerConfigurator,
    IRegistrationContext context)
    {
        endpointConfigurator.UseMessageRetry(r =>
            r.Exponential(
                retryLimit: OrderFlow.NotificationService.Application.Consumers.SendOrderNotificationConsumer.RetryLimit,
                minInterval: TimeSpan.FromSeconds(5),
                maxInterval: TimeSpan.FromSeconds(20),
                intervalDelta: TimeSpan.FromSeconds(5)));

        endpointConfigurator
            .UseEntityFrameworkOutbox<NotificationDbContext>(context);
    }
}
