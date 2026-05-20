using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Application.Common.Validation;
using FluentValidation;

namespace EventTicketing.Application.Validators;

public class DeleteEventCommandValidator : AbstractValidator<DeleteEventCommand>
{
    public DeleteEventCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Event ID is required.");
        RuleFor(x => x.IdempotencyKey).MustBeValidIdempotencyKey();
    }
}