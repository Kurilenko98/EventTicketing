using EventTicketing.Domain.Common;
using MediatR;

namespace EventTicketing.Domain.Events;

public record EventDeletedEvent(Guid EventId, Guid MessageId = default) : INotification, IHasMessageId;