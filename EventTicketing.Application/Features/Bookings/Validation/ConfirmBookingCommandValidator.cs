using EventTicketing.Application.Common.Validation;
using EventTicketing.Application.Features.Bookings.Commands;
using FluentValidation;

namespace EventTicketing.Application.Features.Bookings.Validation
{
    /// <summary>
    /// Validates the <see cref="ConfirmBookingCommand"/>.
    /// </summary>
    public class ConfirmBookingCommandValidator : AbstractValidator<ConfirmBookingCommand>
    {
        /// <summary>
        /// Initializes the validation rules.
        /// </summary>
        public ConfirmBookingCommandValidator()
        {
            RuleFor(x => x.BookingId).NotEmpty();
            RuleFor(x => x.IdempotencyKey).MustBeValidIdempotencyKey();
        }
    }
}