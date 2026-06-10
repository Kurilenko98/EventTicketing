using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

/// <summary>
/// Raised when a booking expires. Includes the affected event IDs so that the
/// cache can be invalidated without loading ticket types.
/// </summary>
[OutboxEventKey("BookingExpired")]
public record BookingExpiredEvent(Guid BookingId, IReadOnlyList<BookingItemInfo> Items, IReadOnlySet<Guid> AffectedEventIds)
    : INotification, IHasMessageId
{
    /// <inheritdoc/>
    public Guid MessageId { get; init; } = Guid.NewGuid();
}