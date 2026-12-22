namespace OrderFlow.BuildingBlocks.Contracts.Commands;

/// <summary>Handled by NotificationService.</summary>
public sealed record SendOrderNotification(Guid OrderId, string Email);
