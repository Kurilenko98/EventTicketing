using EventTicketing.Application.Common.Validation;
using EventTicketing.Application.Features.Bookings.Commands;
using FluentValidation;

namespace EventTicketing.Application.Features.Bookings.Validation
{
    public class CancelBookingCommandValidator : AbstractValidator<CancelBookingCommand>
    {
        public CancelBookingCommandValidator()
        {
            RuleFor(x => x.BookingId).NotEmpty();
            RuleFor(x => x.IdempotencyKey).MustBeValidIdempotencyKey();
        }
    }
}