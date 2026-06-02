using EventTicketing.Application.Common.Validation;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Commands;

public class UpdateEventCommandValidator : AbstractValidator<UpdateEventCommand>
{
    public UpdateEventCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.EndDate)
            .GreaterThan(x => x.StartDate)
            .WithMessage("End date must be after start date.");
        RuleFor(x => x.Location).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TicketTypes).NotEmpty();
        RuleForEach(x => x.TicketTypes).ChildRules(ticketType =>
        {
            ticketType.RuleFor(t => t.Name).NotEmpty().MaximumLength(100);
            ticketType.RuleFor(t => t.Price).GreaterThan(0);
            ticketType.RuleFor(t => t.Quantity).GreaterThan(0);
        });
        // Добавлено для проверки Idempotency-Key (уже существующее расширение)
        RuleFor(x => x.IdempotencyKey).MustBeValidIdempotencyKey();
    }
}