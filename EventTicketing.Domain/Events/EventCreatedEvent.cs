using MediatR;
namespace EventTicketing.Domain.Events;

public record EventCreatedEvent(Guid EventId) : INotification;