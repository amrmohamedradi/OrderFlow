namespace OrderFlow.BuildingBlocks.Contracts.Commands;

/// <summary>Handled by InventoryService.</summary>
public sealed record ReserveStock(Guid OrderId, string Sku, int Quantity);
