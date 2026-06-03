using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

[OutboxEventKey("BookingConfirmed")]
public record BookingConfirmedEvent(Guid BookingId, Guid UserId, IReadOnlyList<Guid> TicketIds)
    : INotification, IHasMessageId
{
    public Guid MessageId { get; init; } = Guid.NewGuid();
}