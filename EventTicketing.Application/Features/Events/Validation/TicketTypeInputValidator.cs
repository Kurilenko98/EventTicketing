using EventTicketing.Application.Features.Events.Commands;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Validation;

/// <summary>
/// Validates the <see cref="TicketTypeInput"/> used in create operations.
/// </summary>
public sealed class TicketTypeInputValidator : AbstractValidator<TicketTypeInput>
{
    /// <summary>
    /// Initializes the validation rules.
    /// </summary>
    public TicketTypeInputValidator()
    {
        RuleFor(t => t.Name).ValidTicketName();
        RuleFor(t => t.Price).ValidTicketPrice();
        RuleFor(t => t.Quantity).ValidTicketQuantity();
    }
}