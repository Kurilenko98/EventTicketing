using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

/// <summary>
/// Raised when the remaining capacity of a ticket type changes. Triggers cache
/// invalidation for the parent event.
/// </summary>
[OutboxEventKey("EventCapacityChanged")]
public record EventCapacityChangedEvent(Guid EventId)
    : INotification, IHasMessageId
{
    /// <inheritdoc/>
    public Guid MessageId { get; init; } = Guid.NewGuid();
}