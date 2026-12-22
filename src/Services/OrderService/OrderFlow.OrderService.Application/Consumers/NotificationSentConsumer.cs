using MassTransit;
using MediatR;
using OrderFlow.BuildingBlocks.Contracts.Events;
using OrderFlow.OrderService.Application.Features.Orders.Commands.ConfirmOrder;

namespace OrderFlow.OrderService.Application.Consumers;

public class NotificationSentConsumer : IConsumer<NotificationSentEvent>
{
    private readonly ISender _sender;

    public NotificationSentConsumer(ISender sender)
    {
        _sender = sender;
    }

    public Task Consume(ConsumeContext<NotificationSentEvent> context) =>
        _sender.Send(new ConfirmOrderCommand(context.Message.OrderId), context.CancellationToken);
}
