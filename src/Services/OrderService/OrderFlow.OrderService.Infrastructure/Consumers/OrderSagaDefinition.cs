using MassTransit;
using OrderFlow.OrderService.Application.Sagas;
using OrderFlow.OrderService.Infrastructure.Persistence;

namespace OrderFlow.OrderService.Infrastructure.Consumers;

public class OrderSagaDefinition : SagaDefinition<OrderSagaState>
{
    public OrderSagaDefinition()
    {
        EndpointName = "order-saga";
    }

    protected override void ConfigureSaga(
        IReceiveEndpointConfigurator endpointConfigurator,
        ISagaConfigurator<OrderSagaState> sagaConfigurator,
        IRegistrationContext context)
    {
        endpointConfigurator.UseMessageRetry(r => r.Intervals(500, 2000, 5000));
        endpointConfigurator.UseEntityFrameworkOutbox<OrderDbContext>(context);
    }
}
