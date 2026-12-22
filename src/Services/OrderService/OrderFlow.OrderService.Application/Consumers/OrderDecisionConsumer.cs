using MassTransit;
using MediatR;
using OrderFlow.OrderService.Application.Features.Orders.Commands.ConfirmOrder;
using OrderFlow.OrderService.Application.Features.Orders.Commands.RejectOrder;
using OrderFlow.OrderService.Application.Sagas;

namespace OrderFlow.OrderService.Application.Consumers;

/// <summary>Applies the saga's final decision to the order.</summary>
public class OrderDecisionConsumer : IConsumer<ConfirmOrder>, IConsumer<RejectOrder>
{
    private readonly ISender _sender;

    public OrderDecisionConsumer(ISender sender)
    {
        _sender = sender;
    }

    public Task Consume(ConsumeContext<ConfirmOrder> context) =>
        _sender.Send(new ConfirmOrderCommand(context.Message.OrderId), context.CancellationToken);

    public Task Consume(ConsumeContext<RejectOrder> context) =>
        _sender.Send(new RejectOrderCommand(context.Message.OrderId, context.Message.Reason), context.CancellationToken);
}
