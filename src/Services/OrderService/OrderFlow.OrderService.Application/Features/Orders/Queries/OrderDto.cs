using OrderFlow.OrderService.Application.Common;
using OrderFlow.OrderService.Domain.Entities;

namespace OrderFlow.OrderService.Application.Features.Orders.Queries;

public sealed record OrderDto(
    Guid Id,
    string CustomerName,
    string Email,
    decimal TotalPrice,
    string Status,
    DateTime CreatedAt)
{
    public static OrderDto From(Order order) => new(
        order.Id,
        order.CustomerName,
        EmailMask.Mask(order.Email),
        order.TotalPrice,
        order.Status.ToString(),
        order.CreatedAt);
}
