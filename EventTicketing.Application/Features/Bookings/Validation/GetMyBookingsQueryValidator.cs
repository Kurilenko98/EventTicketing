using EventTicketing.Application.Features.Bookings.Queries;
using FluentValidation;

namespace EventTicketing.Application.Features.Bookings.Validation;

/// <summary>
/// Validates the <see cref="GetMyBookingsQuery"/>.
/// </summary>
public class GetMyBookingsQueryValidator : AbstractValidator<GetMyBookingsQuery>
{
    /// <summary>
    /// Initializes the validation rules.
    /// </summary>
    public GetMyBookingsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}