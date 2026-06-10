using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

/// <summary>
/// Raised when a booking is confirmed and tickets are generated.
/// </summary>
[OutboxEventKey("BookingConfirmed")]
public record BookingConfirmedEvent(Guid BookingId, Guid UserId, IReadOnlyList<Guid> TicketIds)
    : INotification, IHasMessageId
{
    /// <inheritdoc/>
    public Guid MessageId { get; init; } = Guid.NewGuid();
}