using EventTicketing.Application.Common.Validation;
using EventTicketing.Application.Features.Events.Commands;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Validation;

public class DeleteEventCommandValidator : AbstractValidator<DeleteEventCommand>
{
    public DeleteEventCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Event ID is required.");
        RuleFor(x => x.IdempotencyKey).MustBeValidIdempotencyKey();
    }
}