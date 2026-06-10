using EventTicketing.Application.Features.Events.Queries;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Validation;

/// <summary>
/// Validates the <see cref="GetEventsQuery"/>.
/// </summary>
public sealed class GetEventsQueryValidator : AbstractValidator<GetEventsQuery>
{
    /// <summary>
    /// Initializes the validation rules.
    /// </summary>
    public GetEventsQueryValidator()
    {
        RuleFor(x => x.PageNumber)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Page number must be greater than or equal to 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("Page size must be between 1 and 100.");

        RuleFor(x => x.ToDate)
            .GreaterThanOrEqualTo(x => x.FromDate)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("ToDate must be greater than or equal to FromDate.");
    }
}