using EventTicketing.Application.Features.Bookings.Queries;
using FluentValidation;

namespace EventTicketing.Application.Features.Bookings.Validation;

public class GetMyBookingsQueryValidator : AbstractValidator<GetMyBookingsQuery>
{
    public GetMyBookingsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}