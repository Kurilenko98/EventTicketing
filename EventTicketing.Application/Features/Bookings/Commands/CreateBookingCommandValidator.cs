using EventTicketing.Application.Common.Validation;
using FluentValidation;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public class CreateBookingCommandValidator : AbstractValidator<CreateBookingCommand>
    {
        public CreateBookingCommandValidator()
        {
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.EventId).NotEmpty();
            RuleFor(x => x.TicketTypeId).NotEmpty();
            RuleFor(x => x.Quantity).GreaterThan(0).LessThanOrEqualTo(100);
            RuleFor(x => x.IdempotencyKey).MustBeValidIdempotencyKey();
        }
    }
}