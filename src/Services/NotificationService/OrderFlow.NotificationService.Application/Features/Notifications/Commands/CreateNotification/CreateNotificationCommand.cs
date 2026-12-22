using MediatR;

namespace OrderFlow.NotificationService.Application.Features.Notifications.Commands.CreateNotification;

/// <param name="IsFinalAttempt">
/// When false, an email failure is thrown so the message is retried.
/// When true, it is recorded as a Failed notification instead.
/// </param>
public record CreateNotificationCommand(Guid OrderId, string Email, bool IsFinalAttempt = true)
    : IRequest<CreateNotificationResponse>;
