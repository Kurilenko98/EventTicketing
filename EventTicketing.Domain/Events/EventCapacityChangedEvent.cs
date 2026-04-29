using MediatR;

namespace EventTicketing.Domain.Events;

public record EventCapacityChangedEvent(Guid EventId) : INotification;