using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

/// <summary>
/// Raised when a new event is created.
/// </summary>
[OutboxEventKey("EventCreated")]
public record EventCreatedEvent(Guid EventId)
    : INotification, IHasMessageId
{
    /// <inheritdoc/>
    public Guid MessageId { get; init; } = Guid.NewGuid();
}