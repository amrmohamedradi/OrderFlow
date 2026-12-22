using MassTransit;

namespace OrderFlow.OrderService.Application.Sagas;

/// <summary>One row per order: what the saga has to remember between messages.</summary>
public class OrderSagaState : SagaStateMachineInstance
{
    /// <summary>The order id.</summary>
    public Guid CorrelationId { get; set; }

    public string CurrentState { get; set; } = default!;

    public string Email { get; set; } = default!;
}
