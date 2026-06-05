using EventTicketing.Application.Features.Events.Commands;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Validation;

public sealed class TicketTypeCommandInputValidator : AbstractValidator<TicketTypeCommandInput>
{
    public TicketTypeCommandInputValidator()
    {
        RuleFor(t => t.Name).ValidTicketName();
        RuleFor(t => t.Price).ValidTicketPrice();
        RuleFor(t => t.Quantity).ValidTicketQuantity();

        // Поле Id опционально (null для новых типов билетов при обновлении Event), 
        // поэтому отдельной жесткой проверки на NotEmpty здесь не требуется.
    }
}