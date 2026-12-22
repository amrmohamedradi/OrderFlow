namespace OrderFlow.OrderService.Application.Common.Exceptions;

/// <summary>Raised by the persistence layer, so the application does not depend on SQL Server error codes.</summary>
public sealed class UniqueConstraintException : Exception
{
    public UniqueConstraintException(Exception inner) : base("A unique constraint was violated.", inner)
    {
    }
}
