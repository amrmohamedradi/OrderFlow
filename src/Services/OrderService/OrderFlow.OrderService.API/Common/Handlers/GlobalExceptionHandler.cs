using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using OrderFlow.OrderService.Application.Common.Exceptions;
using OrderFlow.OrderService.Domain.Exceptions;

namespace OrderFlow.OrderService.API.Common.Handlers;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var response = exception switch
        {
            NotFoundException => Results.NotFound(new
            {
                error = exception.Message
            }),

            IdempotencyKeyReusedException => Results.UnprocessableEntity(new
            {
                error = exception.Message
            }),

            // Must come before DomainException, its base type.
            InvalidOrderStateException => Results.Conflict(new
            {
                error = exception.Message
            }),

            DbUpdateConcurrencyException => Results.Conflict(new
            {
                error = "The order was changed by another request. Reload it and try again."
            }),

            DomainException => Results.BadRequest(new
            {
                error = exception.Message
            }),

            ValidationException validationException => Results.BadRequest(new
            {
                errors = validationException.Errors
                    .Select(x => x.ErrorMessage)
            }),

            _ => Results.Problem(
                title: "Internal Server Error",
                statusCode: StatusCodes.Status500InternalServerError)
        };

        await response.ExecuteAsync(httpContext);

        return true;
    }
}