using EventTicketing.Application.Common.Validation;
using EventTicketing.Application.Features.Bookings.Commands;
using FluentValidation;

namespace EventTicketing.Application.Features.Bookings.Validation
{
    /// <summary>
    /// Validates the <see cref="CancelBookingCommand"/>.
    /// </summary>
    public class CancelBookingCommandValidator : AbstractValidator<CancelBookingCommand>
    {
        /// <summary>
        /// Initializes the validation rules.
        /// </summary>
        public CancelBookingCommandValidator()
        {
            RuleFor(x => x.BookingId).NotEmpty();
            RuleFor(x => x.IdempotencyKey).MustBeValidIdempotencyKey();
        }
    }
}