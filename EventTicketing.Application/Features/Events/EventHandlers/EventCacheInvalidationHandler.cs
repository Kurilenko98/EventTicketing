using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Events;
using MediatR;

namespace EventTicketing.Application.Features.Events.EventHandlers;

public class EventCacheInvalidationHandler :
    INotificationHandler<EventCreatedEvent>,
    INotificationHandler<EventUpdatedEvent>,
    INotificationHandler<EventDeletedEvent>,
    INotificationHandler<EventCapacityChangedEvent>
{
    private readonly ICacheService _cacheService;

    public EventCacheInvalidationHandler(ICacheService cacheService) => _cacheService = cacheService;

    // Cache invalidation for capacity changes is the sole responsibility of
    // EventCapacityChangedEvent, fired by TicketType.TryReserve() and Release().
    // No other handler should duplicate this invalidation for booking lifecycle events.
    public async Task Handle(EventCreatedEvent notification, CancellationToken ct)
    {
        await _cacheService.IncrementAsync(CacheConstants.EventsListVersionKey, ct);
        await _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
    }

    public async Task Handle(EventUpdatedEvent notification, CancellationToken ct)
    {
        await _cacheService.IncrementAsync(CacheConstants.EventsListVersionKey, ct);
        await _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
    }

    public async Task Handle(EventDeletedEvent notification, CancellationToken ct)
    {
        await _cacheService.IncrementAsync(CacheConstants.EventsListVersionKey, ct);
        await _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
    }
    public Task Handle(EventCapacityChangedEvent notification, CancellationToken ct)
        => _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
}