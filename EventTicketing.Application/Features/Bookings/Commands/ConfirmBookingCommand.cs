using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record ConfirmBookingCommand(Guid BookingId, Guid UserId) : IRequest<ConfirmBookingResult>;

    public record ConfirmBookingResult(List<string> TicketNumbers);
}