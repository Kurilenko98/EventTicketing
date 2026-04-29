using MediatR;

namespace EventTicketing.Domain.Events;

public record BookingConfirmedEvent(Guid BookingId, Guid UserId, List<Guid> TicketIds) : INotification;