using EventTicketing.Application.Features.Events.Commands;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Validation;

/// <summary>
/// Validates the <see cref="TicketTypeCommandInput"/> used in update operations.
/// </summary>
public sealed class TicketTypeCommandInputValidator : AbstractValidator<TicketTypeCommandInput>
{
    /// <summary>
    /// Initializes the validation rules. The <see cref="TicketTypeCommandInput.Id"/>
    /// property is optional (null for new ticket types).
    /// </summary>
    public TicketTypeCommandInputValidator()
    {
        RuleFor(t => t.Name).ValidTicketName();
        RuleFor(t => t.Price).ValidTicketPrice();
        RuleFor(t => t.Quantity).ValidTicketQuantity();
    }
}