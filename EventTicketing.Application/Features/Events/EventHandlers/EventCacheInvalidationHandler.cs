using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Events;
using MediatR;

namespace EventTicketing.Application.Features.Events.EventHandlers;

public class EventCacheInvalidationHandler : INotificationHandler<EventCapacityChangedEvent>
{
    private readonly ICacheService _cacheService;

    public EventCacheInvalidationHandler(ICacheService cacheService) => _cacheService = cacheService;

    public async Task Handle(EventCapacityChangedEvent notification, CancellationToken cancellationToken)
    {
        await _cacheService.InvalidateTagAsync($"events:{notification.EventId}", cancellationToken);
        await _cacheService.InvalidateTagAsync("events:list", cancellationToken);
    }
}