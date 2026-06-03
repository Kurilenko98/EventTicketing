using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

[OutboxEventKey("EventCapacityChanged")]
public record EventCapacityChangedEvent(Guid EventId)
    : INotification, IHasMessageId
{
    public Guid MessageId { get; init; } = Guid.NewGuid();
}