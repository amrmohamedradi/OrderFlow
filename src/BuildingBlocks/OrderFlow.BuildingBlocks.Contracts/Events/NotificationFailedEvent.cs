namespace OrderFlow.BuildingBlocks.Contracts.Events;

/// <summary>Every email attempt failed.</summary>
public sealed record NotificationFailedEvent(Guid OrderId);
