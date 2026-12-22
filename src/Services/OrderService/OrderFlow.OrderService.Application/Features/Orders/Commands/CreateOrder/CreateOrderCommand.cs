using System.Text.Json.Serialization;
using MediatR;
namespace OrderFlow.OrderService.Application.Features.Orders.Commands.CreateOrder;

public sealed record CreateOrderCommand(
    string CustomerName,
    string Email,
    decimal TotalPrice,
    string Sku,
    int Quantity) : IRequest<CreateOrderResponse>
{
    /// <summary>Set from the Idempotency-Key header, never from the body.</summary>
    [JsonIgnore]
    public string? IdempotencyKey { get; init; }
}
