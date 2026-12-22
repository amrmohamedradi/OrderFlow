namespace OrderFlow.BuildingBlocks.Contracts.Commands;

/// <summary>Compensates ReserveStock. Handled by InventoryService.</summary>
public sealed record ReleaseStock(Guid OrderId);
