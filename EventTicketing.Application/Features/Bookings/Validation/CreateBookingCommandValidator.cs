using EventTicketing.Application.Common.Validation;
using EventTicketing.Application.Features.Bookings.Commands;
using FluentValidation;

namespace EventTicketing.Application.Features.Bookings.Validation
{
    public class CreateBookingCommandValidator : AbstractValidator<CreateBookingCommand>
    {
        public CreateBookingCommandValidator()
        {
            RuleFor(x => x.EventId).NotEmpty();
            RuleFor(x => x.TicketTypeId).NotEmpty();
            RuleFor(x => x.Quantity).GreaterThan(0).LessThanOrEqualTo(100);
            RuleFor(x => x.IdempotencyKey).MustBeValidIdempotencyKey();
        }
    }
}