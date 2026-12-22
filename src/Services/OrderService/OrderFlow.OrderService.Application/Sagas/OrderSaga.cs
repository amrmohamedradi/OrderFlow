using MassTransit;
using OrderFlow.BuildingBlocks.Contracts.Commands;
using OrderFlow.BuildingBlocks.Contracts.Events;

namespace OrderFlow.OrderService.Application.Sagas;

/// <summary>
/// Coordinates one order across the services. There is no distributed transaction: each service commits
/// on its own, and when a later step fails the saga undoes the earlier ones (ReleaseStock).
///
///   ReservingStock --StockReserved--> NotifyingCustomer --NotificationSent--> Completed
///         |                                  |
///    StockRejected                   NotificationFailed (stock is released)
///         +------------> Cancelled <---------+
///
/// The customer can also cancel while either step is running.
/// </summary>
public class OrderSaga : MassTransitStateMachine<OrderSagaState>
{
    public State ReservingStock { get; private set; } = null!;
    public State NotifyingCustomer { get; private set; } = null!;
    public State Completed { get; private set; } = null!;
    public State Cancelled { get; private set; } = null!;

    public Event<OrderCreatedEvent> OrderCreated { get; private set; } = null!;
    public Event<StockReservedEvent> StockReserved { get; private set; } = null!;
    public Event<StockRejectedEvent> StockRejected { get; private set; } = null!;
    public Event<NotificationSentEvent> NotificationSent { get; private set; } = null!;
    public Event<NotificationFailedEvent> NotificationFailed { get; private set; } = null!;
    public Event<OrderCancelledEvent> OrderCancelled { get; private set; } = null!;

    public OrderSaga()
    {
        InstanceState(x => x.CurrentState);

        Event(() => OrderCreated, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => StockReserved, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => StockRejected, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => NotificationSent, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => NotificationFailed, x => x.CorrelateById(m => m.Message.OrderId));
        Event(() => OrderCancelled, x =>
        {
            x.CorrelateById(m => m.Message.OrderId);
            // A cancel can overtake OrderCreated in the queue. Failing puts it through the retry policy.
            x.OnMissingInstance(m => m.Fault());
        });

        Initially(
            When(OrderCreated)
                .Then(x => x.Saga.Email = x.Message.Email)
                .Publish(x => new ReserveStock(x.Message.OrderId, x.Message.Sku, x.Message.Quantity))
                .TransitionTo(ReservingStock));

        During(ReservingStock,
            When(StockReserved)
                .Publish(x => new SendOrderNotification(x.Saga.CorrelationId, x.Saga.Email))
                .TransitionTo(NotifyingCustomer),
            When(StockRejected)
                .Publish(x => new RejectOrder(x.Saga.CorrelationId, x.Message.Reason))
                .TransitionTo(Cancelled),
            // Nothing to release yet: the answer to ReserveStock is handled in Cancelled below.
            When(OrderCancelled)
                .TransitionTo(Cancelled));

        During(NotifyingCustomer,
            When(NotificationSent)
                .Publish(x => new ConfirmOrder(x.Saga.CorrelationId))
                .TransitionTo(Completed),
            When(NotificationFailed)
                .Publish(x => new ReleaseStock(x.Saga.CorrelationId))
                .Publish(x => new RejectOrder(x.Saga.CorrelationId, "The confirmation email could not be sent."))
                .TransitionTo(Cancelled));

        // In Completed too: the cancel may have been saved just before ConfirmOrder was handled.
        During(NotifyingCustomer, Completed,
            When(OrderCancelled)
                .Publish(x => new ReleaseStock(x.Saga.CorrelationId))
                .TransitionTo(Cancelled));

        During(Cancelled,
            // Cancelled while the reservation was in flight, and it succeeded after all.
            When(StockReserved)
                .Publish(x => new ReleaseStock(x.Saga.CorrelationId)),
            Ignore(StockRejected),
            Ignore(NotificationSent),
            Ignore(NotificationFailed),
            Ignore(OrderCancelled));
    }
}
