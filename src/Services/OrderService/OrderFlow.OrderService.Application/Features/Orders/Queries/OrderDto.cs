using OrderFlow.OrderService.Application.Common;
using OrderFlow.OrderService.Domain.Entities;

namespace OrderFlow.OrderService.Application.Features.Orders.Queries;

public sealed record OrderDto(
    Guid Id,
    string CustomerName,
    string Email,
    decimal TotalPrice,
    string Sku,
    int Quantity,
    string Status,
    string? CancellationReason,
    DateTime CreatedAt)
{
    /// <summary>Where the saga is. Only filled when a single order is read.</summary>
    public string? Step { get; init; }

    public static OrderDto From(Order order) => new(
        order.Id,
        order.CustomerName,
        EmailMask.Mask(order.Email),
        order.TotalPrice,
        order.Sku,
        order.Quantity,
        order.Status.ToString(),
        order.CancellationReason,
        order.CreatedAt);
}
