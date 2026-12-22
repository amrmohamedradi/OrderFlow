using MediatR;
using OrderFlow.BuildingBlocks.Contracts.Events;
using OrderFlow.OrderService.Application.Common.Exceptions;
using OrderFlow.OrderService.Application.Features.Orders.Queries;
using OrderFlow.OrderService.Application.Interfaces.Messaging;
using OrderFlow.OrderService.Application.Interfaces.Persistence;
using OrderFlow.OrderService.Application.Interfaces.Repositories;

namespace OrderFlow.OrderService.Application.Features.Orders.Commands.CancelOrder;

public sealed record CancelOrderCommand(Guid Id) : IRequest<OrderDto>;

public sealed class CancelOrderCommandHandler : IRequestHandler<CancelOrderCommand, OrderDto>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEventPublisher _eventPublisher;

    public CancelOrderCommandHandler(
        IOrderRepository orderRepository,
        IUnitOfWork unitOfWork,
        IEventPublisher eventPublisher)
    {
        _orderRepository = orderRepository;
        _unitOfWork = unitOfWork;
        _eventPublisher = eventPublisher;
    }

    public async Task<OrderDto> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _orderRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException($"Order {request.Id} was not found.");

        order.Cancel("Cancelled by the customer.");

        // The saga gives back any stock that was already reserved.
        await _eventPublisher.PublishAsync(new OrderCancelledEvent(order.Id), cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return OrderDto.From(order);
    }
}
