using FluentValidation;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public class ConfirmBookingCommandValidator : AbstractValidator<ConfirmBookingCommand>
    {
        public ConfirmBookingCommandValidator()
        {
            RuleFor(x => x.BookingId).NotEmpty();
            RuleFor(x => x.UserId).NotEmpty();
        }
    }
}