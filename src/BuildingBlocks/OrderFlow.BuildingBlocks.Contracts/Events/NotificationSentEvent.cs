namespace OrderFlow.BuildingBlocks.Contracts.Events;

public sealed record NotificationSentEvent(
    Guid OrderId,
    Guid NotificationId,
    DateTime SentAt);
