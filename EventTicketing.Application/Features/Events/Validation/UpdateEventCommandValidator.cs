using EventTicketing.Application.Common.Validation;
using EventTicketing.Application.Features.Events.Validation;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Commands;

/// <summary>
/// Validates the <see cref="UpdateEventCommand"/>.
/// </summary>
public sealed class UpdateEventCommandValidator : AbstractValidator<UpdateEventCommand>
{
    /// <summary>
    /// Initializes the validation rules.
    /// </summary>
    public UpdateEventCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        RuleFor(x => x.Title).ValidTitle();
        RuleFor(x => x.Description).ValidDescription();
        RuleFor(x => x.Location).ValidLocation();

        RuleFor(x => x.EndDate)
            .GreaterThan(x => x.StartDate)
            .WithMessage("End date must be after start date.");

        RuleFor(x => x.TicketTypes).NotEmpty();

        RuleForEach(x => x.TicketTypes)
    .SetValidator(new TicketTypeCommandInputValidator());

        RuleFor(x => x.IdempotencyKey)
            .MustBeValidIdempotencyKey();
    }
}