using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record ConfirmBookingCommand(Guid BookingId) : IRequest<ConfirmBookingResult>;

    public record ConfirmBookingResult(List<string> TicketNumbers);
}