namespace OrderFlow.BuildingBlocks.Contracts.Events;

public sealed record StockRejectedEvent(Guid OrderId, string Reason);
