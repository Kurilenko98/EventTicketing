using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

/// <summary>
/// Raised when an event is deleted.
/// </summary>
[OutboxEventKey("EventDeleted")]
public record EventDeletedEvent(Guid EventId)
    : INotification, IHasMessageId
{
    /// <inheritdoc/>
    public Guid MessageId { get; init; } = Guid.NewGuid();
}