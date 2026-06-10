using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

/// <summary>
/// Raised when a booking is cancelled. Carries the line items that were released
/// back to inventory.
/// </summary>
[OutboxEventKey("BookingCancelled")]
public record BookingCancelledEvent(Guid BookingId, IReadOnlyList<BookingItemInfo> Items)
    : INotification, IHasMessageId
{
    /// <inheritdoc/>
    public Guid MessageId { get; init; } = Guid.NewGuid();
}