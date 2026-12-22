using MediatR;
using OrderFlow.NotificationService.Application.Interfaces.Repositories;

namespace OrderFlow.NotificationService.Application.Features.Notifications.Queries.GetNotificationByOrderId;

/// <summary>Returns null while the notification has not been processed yet.</summary>
public sealed record GetNotificationByOrderIdQuery(Guid OrderId) : IRequest<NotificationDto?>;

public sealed record NotificationDto(Guid Id, Guid OrderId, string Status, DateTime CreatedAt, DateTime? SentAt);

public sealed class GetNotificationByOrderIdQueryHandler
    : IRequestHandler<GetNotificationByOrderIdQuery, NotificationDto?>
{
    private readonly INotificationRepository _notificationRepository;

    public GetNotificationByOrderIdQueryHandler(INotificationRepository notificationRepository)
    {
        _notificationRepository = notificationRepository;
    }

    public async Task<NotificationDto?> Handle(
        GetNotificationByOrderIdQuery request,
        CancellationToken cancellationToken)
    {
        var notification = await _notificationRepository.GetByOrderIdAsync(request.OrderId, cancellationToken);

        return notification is null
            ? null
            : new NotificationDto(
                notification.Id,
                notification.OrderId,
                notification.Status.ToString(),
                notification.CreatedAt,
                notification.SentAt);
    }
}
