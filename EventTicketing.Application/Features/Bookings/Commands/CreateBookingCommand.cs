using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EventTicketing.Application.Features.Bookings.Commands
{
    public record CreateBookingCommand(Guid UserId, Guid EventId, Guid TicketTypeId, int Quantity) : IRequest<CreateBookingResult>;

    public record CreateBookingResult(Guid BookingId, DateTimeOffset ExpiresAt);

}
