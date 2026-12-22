namespace OrderFlow.OrderService.Domain.Exceptions;

/// <summary>The request is valid, but the order is no longer in a state that allows it (HTTP 409).</summary>
public sealed class InvalidOrderStateException : DomainException
{
    public InvalidOrderStateException(string message) : base(message)
    {
    }
}
