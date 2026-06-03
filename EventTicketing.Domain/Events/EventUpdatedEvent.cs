using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

[OutboxEventKey("EventUpdated")]
public record EventUpdatedEvent(Guid EventId)
    : INotification, IHasMessageId
{
    public Guid MessageId { get; init; } = Guid.NewGuid();
}