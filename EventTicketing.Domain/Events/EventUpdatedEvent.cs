using MediatR;
namespace EventTicketing.Domain.Events;

public record EventUpdatedEvent(Guid EventId) : INotification;