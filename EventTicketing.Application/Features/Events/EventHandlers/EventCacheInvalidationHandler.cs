using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Events;
using MediatR;

namespace EventTicketing.Application.Features.Events.EventHandlers;

/// <summary>
/// Centralized cache invalidation handler for all event-related domain events.
/// Increments the list version key and invalidates the event-specific tag so
/// that cached event details and lists are refreshed.
/// Capacity changes are handled exclusively by <see cref="EventCapacityChangedEvent"/>,
/// preventing duplicate invalidation from booking lifecycle events.
/// </summary>
public class EventCacheInvalidationHandler :
    INotificationHandler<EventCreatedEvent>,
    INotificationHandler<EventUpdatedEvent>,
    INotificationHandler<EventDeletedEvent>,
    INotificationHandler<EventCapacityChangedEvent>
{
    private readonly ICacheService _cacheService;

    /// <summary>
    /// Initializes the handler with the required cache service.
    /// </summary>
    public EventCacheInvalidationHandler(ICacheService cacheService) => _cacheService = cacheService;

    /// <inheritdoc/>
    public async Task Handle(EventCreatedEvent notification, CancellationToken ct)
    {
        await _cacheService.IncrementAsync(CacheConstants.EventsListVersionKey, ct);
        await _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
    }

    /// <inheritdoc/>
    public async Task Handle(EventUpdatedEvent notification, CancellationToken ct)
    {
        await _cacheService.IncrementAsync(CacheConstants.EventsListVersionKey, ct);
        await _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
    }

    /// <inheritdoc/>
    public async Task Handle(EventDeletedEvent notification, CancellationToken ct)
    {
        await _cacheService.IncrementAsync(CacheConstants.EventsListVersionKey, ct);
        await _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
    }

    /// <summary>
    /// Handles capacity changes by invalidating the specific event's tag.
    /// Does not increment the list version key to avoid unnecessary list cache
    /// misses.
    /// </summary>
    public Task Handle(EventCapacityChangedEvent notification, CancellationToken ct)
        => _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
}