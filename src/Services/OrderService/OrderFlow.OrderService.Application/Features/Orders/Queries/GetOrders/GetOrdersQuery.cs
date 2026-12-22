using FluentValidation;
using MediatR;
using OrderFlow.OrderService.Application.Interfaces.Repositories;

namespace OrderFlow.OrderService.Application.Features.Orders.Queries.GetOrders;

public sealed record GetOrdersQuery(int Page = 1, int PageSize = 20) : IRequest<GetOrdersResponse>;

public sealed record GetOrdersResponse(IReadOnlyList<OrderDto> Items, int Page, int PageSize, int TotalCount);

public sealed class GetOrdersQueryValidator : AbstractValidator<GetOrdersQuery>
{
    public GetOrdersQueryValidator()
    {
        // The upper bound on Page keeps (Page - 1) * PageSize inside an int.
        RuleFor(x => x.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetOrdersQueryHandler : IRequestHandler<GetOrdersQuery, GetOrdersResponse>
{
    private readonly IOrderRepository _orderRepository;

    public GetOrdersQueryHandler(IOrderRepository orderRepository)
    {
        _orderRepository = orderRepository;
    }

    public async Task<GetOrdersResponse> Handle(GetOrdersQuery request, CancellationToken cancellationToken)
    {
        var (items, totalCount) = await _orderRepository.GetPageAsync(
            request.Page, request.PageSize, cancellationToken);

        return new GetOrdersResponse(
            items.Select(OrderDto.From).ToList(), request.Page, request.PageSize, totalCount);
    }
}
