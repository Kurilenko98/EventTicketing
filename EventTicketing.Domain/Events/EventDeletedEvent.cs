using MediatR;
namespace EventTicketing.Domain.Events;

public record EventDeletedEvent(Guid EventId) : INotification;