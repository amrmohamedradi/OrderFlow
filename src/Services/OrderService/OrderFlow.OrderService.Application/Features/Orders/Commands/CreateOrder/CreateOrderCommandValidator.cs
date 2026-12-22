using FluentValidation;

namespace OrderFlow.OrderService.Application.Features.Orders.Commands.CreateOrder;

public class CreateOrderCommandValidator  : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(x => x.CustomerName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Email)
            .NotEmpty()
            .MaximumLength(255)
            .EmailAddress();

        RuleFor(x => x.TotalPrice)
            .GreaterThan(0)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true);

        RuleFor(x => x.Sku)
            .NotEmpty()
            .MaximumLength(50);

        RuleFor(x => x.Quantity)
            .InclusiveBetween(1, 100);

        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(100);
    }
}
