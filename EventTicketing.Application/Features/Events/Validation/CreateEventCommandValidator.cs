using EventTicketing.Application.Features.Events.Validation;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Commands;

public sealed class CreateEventCommandValidator : AbstractValidator<CreateEventCommand>
{
    public CreateEventCommandValidator()
    {
        RuleFor(x => x.OrganizerId)
            .NotEmpty()
            .WithMessage("OrganizerId is required.");

        RuleFor(x => x.Title).ValidTitle();
        RuleFor(x => x.Description).ValidDescription();
        RuleFor(x => x.Location).ValidLocation();

        RuleFor(x => x.EndDate)
            .GreaterThan(x => x.StartDate)
            .WithMessage("End date must be after start date.");

        RuleFor(x => x.TicketTypes)
            .NotEmpty()
            .WithMessage("At least one ticket type is required.");

        RuleForEach(x => x.TicketTypes)
            .SetValidator(new TicketTypeInputValidator());
    }
}