namespace OrderFlow.OrderService.Application.Sagas;

// The saga decides, these commands change the order. They stay inside OrderService.

public sealed record ConfirmOrder(Guid OrderId);

public sealed record RejectOrder(Guid OrderId, string Reason);
