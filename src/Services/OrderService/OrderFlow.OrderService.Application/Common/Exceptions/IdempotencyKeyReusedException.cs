namespace OrderFlow.OrderService.Application.Common.Exceptions;

public sealed class IdempotencyKeyReusedException : Exception
{
    public IdempotencyKeyReusedException()
        : base("This Idempotency-Key was already used for a different order.")
    {
    }
}
