namespace OrderFlow.BuildingBlocks.Contracts.Events;

/// <summary>The customer cancelled the order. Not published when the saga itself rejects it.</summary>
public sealed record OrderCancelledEvent(Guid OrderId);
