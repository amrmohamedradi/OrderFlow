using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderFlow.BuildingBlocks.Contracts.Commands;
using OrderFlow.BuildingBlocks.Contracts.Events;
using OrderFlow.NotificationService.Application.Features.Notifications.Commands.CreateNotification;

namespace OrderFlow.NotificationService.Application.Consumers;

public class SendOrderNotificationConsumer : IConsumer<SendOrderNotification>
{
    /// <summary>Retries after the first attempt. Shared with the endpoint's retry policy.</summary>
    public const int RetryLimit = 3;

    private readonly ISender _sender;
    private readonly ILogger<SendOrderNotificationConsumer> _logger;

    public SendOrderNotificationConsumer(ISender sender, ILogger<SendOrderNotificationConsumer> logger)
    {
        _sender = sender;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<SendOrderNotification> context)
    {
        var correlationId = context.CorrelationId ?? Guid.NewGuid();
        _logger.LogInformation(
            "Received SendOrderNotification. CorrelationId: {CorrelationId}, OrderId: {OrderId}, Attempt: {Attempt}",
            correlationId, context.Message.OrderId, context.GetRetryAttempt() + 1);

        using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            try
            {
                var command = new CreateNotificationCommand(
                    context.Message.OrderId,
                    context.Message.Email,
                    IsFinalAttempt: context.GetRetryAttempt() >= RetryLimit);
                var notification = await _sender.Send(command);

                // Goes through the outbox, so it is committed together with the notification row.
                if (notification.SentAt is { } sentAt)
                {
                    await context.Publish(
                        new NotificationSentEvent(context.Message.OrderId, notification.Id, sentAt));
                }
                else
                {
                    await context.Publish(new NotificationFailedEvent(context.Message.OrderId));
                }

                _logger.LogInformation(
                    "CreateNotificationCommand dispatched successfully for OrderId: {OrderId}",
                    context.Message.OrderId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Failed to process SendOrderNotification for OrderId: {OrderId}.",
                    context.Message.OrderId);
                throw;
            }
        }
    }
}
