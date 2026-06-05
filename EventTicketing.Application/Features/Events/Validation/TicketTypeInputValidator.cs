using EventTicketing.Application.Features.Events.Commands;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Validation;

public sealed class TicketTypeInputValidator : AbstractValidator<TicketTypeInput>
{
    public TicketTypeInputValidator()
    {
        RuleFor(t => t.Name).ValidTicketName();
        RuleFor(t => t.Price).ValidTicketPrice();
        RuleFor(t => t.Quantity).ValidTicketQuantity();
    }
}