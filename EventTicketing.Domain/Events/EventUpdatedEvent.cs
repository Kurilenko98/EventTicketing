using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

/// <summary>
/// Raised when an event's details are updated.
/// </summary>
[OutboxEventKey("EventUpdated")]
public record EventUpdatedEvent(Guid EventId)
    : INotification, IHasMessageId
{
    /// <inheritdoc/>
    public Guid MessageId { get; init; } = Guid.NewGuid();
}