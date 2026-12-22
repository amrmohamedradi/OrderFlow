using System.Text.Json.Serialization;
using OrderFlow.OrderService.Domain.Entities;

namespace OrderFlow.OrderService.Application.Features.Orders.Commands.CreateOrder;

public sealed record CreateOrderResponse(
    Guid Id,
    string CustomerName,
    string Email,
    decimal TotalPrice,
    string Sku,
    int Quantity,
    string Status,
    DateTime CreatedAt)
{
    /// <summary>True when an earlier request with the same key already created this order.</summary>
    [JsonIgnore]
    public bool Replayed { get; init; }

    public static CreateOrderResponse From(Order order, bool replayed = false) =>
        new(order.Id, order.CustomerName, order.Email, order.TotalPrice, order.Sku, order.Quantity,
            order.Status.ToString(), order.CreatedAt)
        {
            Replayed = replayed
        };
}
