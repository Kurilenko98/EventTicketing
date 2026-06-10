using EventTicketing.Application.Common.Validation;
using EventTicketing.Application.Features.Events.Commands;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Validation;

/// <summary>
/// Validates the <see cref="DeleteEventCommand"/>.
/// </summary>
public class DeleteEventCommandValidator : AbstractValidator<DeleteEventCommand>
{
    /// <summary>
    /// Initializes the validation rules.
    /// </summary>
    public DeleteEventCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Event ID is required.");
        RuleFor(x => x.IdempotencyKey).MustBeValidIdempotencyKey();
    }
}