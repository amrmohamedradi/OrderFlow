using MediatR;
using Microsoft.Extensions.Logging;
using OrderFlow.OrderService.Application.Common.Exceptions;
using OrderFlow.OrderService.Application.Interfaces.Persistence;
using OrderFlow.OrderService.Application.Interfaces.Repositories;
using OrderFlow.OrderService.Domain.Enums;

namespace OrderFlow.OrderService.Application.Features.Orders.Commands.RejectOrder;

public sealed record RejectOrderCommand(Guid OrderId, string Reason) : IRequest;

public sealed class RejectOrderCommandHandler : IRequestHandler<RejectOrderCommand>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<RejectOrderCommandHandler> _logger;

    public RejectOrderCommandHandler(
        IOrderRepository orderRepository,
        IUnitOfWork unitOfWork,
        ILogger<RejectOrderCommandHandler> logger)
    {
        _orderRepository = orderRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task Handle(RejectOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _orderRepository.GetByIdAsync(request.OrderId, cancellationToken)
            ?? throw new NotFoundException($"Order {request.OrderId} was not found.");

        // Triggered by an event, so it must be idempotent: the message can be redelivered,
        // or arrive after the order was cancelled. Neither is an error worth retrying.
        if (order.Status != OrderStatus.Pending)
        {
            _logger.LogInformation(
                "Order {OrderId} is already {Status}; rejection ignored.", order.Id, order.Status);
            return;
        }

        order.Cancel(request.Reason);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Order {OrderId} rejected: {Reason}", order.Id, request.Reason);
    }
}
