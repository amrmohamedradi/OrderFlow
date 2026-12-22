using MediatR;
using Microsoft.AspNetCore.Mvc;
using OrderFlow.OrderService.Application.Features.Orders.Commands.CancelOrder;
using OrderFlow.OrderService.Application.Features.Orders.Commands.CreateOrder;
using OrderFlow.OrderService.Application.Features.Orders.Queries;
using OrderFlow.OrderService.Application.Features.Orders.Queries.GetOrderById;
using OrderFlow.OrderService.Application.Features.Orders.Queries.GetOrders;

namespace OrderFlow.OrderService.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly ISender _sender;
    public OrdersController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost]
    [ProducesResponseType<CreateOrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> PostOrder(
        CreateOrderCommand command,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(
            command with { IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey },
            cancellationToken);

        if (response.Replayed)
            Response.Headers["Idempotency-Replayed"] = "true";

        return Created($"/api/orders/{response.Id}", response);
    }

    [HttpGet]
    [ProducesResponseType<GetOrdersResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetOrders(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await _sender.Send(new GetOrdersQuery(page, pageSize), cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrder(Guid id, CancellationToken cancellationToken) =>
        Ok(await _sender.Send(new GetOrderByIdQuery(id), cancellationToken));

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelOrder(Guid id, CancellationToken cancellationToken) =>
        Ok(await _sender.Send(new CancelOrderCommand(id), cancellationToken));
}
