using MediatR;
using OrderFlow.OrderService.Application.Common.Exceptions;
using OrderFlow.OrderService.Application.Features.Orders.Queries;
using OrderFlow.OrderService.Application.Interfaces.Persistence;
using OrderFlow.OrderService.Application.Interfaces.Repositories;

namespace OrderFlow.OrderService.Application.Features.Orders.Commands.CancelOrder;

public sealed record CancelOrderCommand(Guid Id) : IRequest<OrderDto>;

public sealed class CancelOrderCommandHandler : IRequestHandler<CancelOrderCommand, OrderDto>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IUnitOfWork _unitOfWork;

    public CancelOrderCommandHandler(IOrderRepository orderRepository, IUnitOfWork unitOfWork)
    {
        _orderRepository = orderRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<OrderDto> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _orderRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException($"Order {request.Id} was not found.");

        order.Cancel();
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return OrderDto.From(order);
    }
}
