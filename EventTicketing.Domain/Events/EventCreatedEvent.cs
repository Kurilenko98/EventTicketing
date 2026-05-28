using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

public record EventCreatedEvent(Guid EventId, Guid MessageId = default) : INotification, IHasMessageId;