using MediatR;
using OrderFlow.OrderService.Application.Common.Exceptions;
using OrderFlow.OrderService.Application.Interfaces.Repositories;

namespace OrderFlow.OrderService.Application.Features.Orders.Queries.GetOrderById;

public sealed record GetOrderByIdQuery(Guid Id) : IRequest<OrderDto>;

public sealed class GetOrderByIdQueryHandler : IRequestHandler<GetOrderByIdQuery, OrderDto>
{
    private readonly IOrderRepository _orderRepository;

    public GetOrderByIdQueryHandler(IOrderRepository orderRepository)
    {
        _orderRepository = orderRepository;
    }

    public async Task<OrderDto> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var order = await _orderRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException($"Order {request.Id} was not found.");

        return OrderDto.From(order) with
        {
            Step = await _orderRepository.GetSagaStepAsync(order.Id, cancellationToken)
        };
    }
}
