using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.Commands;

public record ExpireBookingCommand(Guid BookingId) : IRequest, ITransactionalCommand, IConcurrentCommand;