using MediatR;
using Microsoft.AspNetCore.Mvc;
using OrderFlow.NotificationService.Application.Features.Notifications.Queries.GetNotificationByOrderId;

namespace OrderFlow.NotificationService.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
    private readonly ISender _sender;

    public NotificationsController(ISender sender)
    {
        _sender = sender;
    }

    /// <summary>204 means "not processed yet", which is normal in an asynchronous flow.</summary>
    [HttpGet("{orderId:guid}")]
    [ProducesResponseType<NotificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GetByOrderId(Guid orderId, CancellationToken cancellationToken)
    {
        var notification = await _sender.Send(new GetNotificationByOrderIdQuery(orderId), cancellationToken);
        return notification is null ? NoContent() : Ok(notification);
    }
}
