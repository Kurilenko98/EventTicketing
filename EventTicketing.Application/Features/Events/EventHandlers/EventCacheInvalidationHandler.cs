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

    // Структурные изменения — инвалидируем и список (через версию), и детали
    public async Task Handle(EventCreatedEvent notification, CancellationToken ct)
    {
        await _cacheService.IncrementAsync(CacheConstants.EventsListVersionKey, ct);
        await _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
    }

    public async Task Handle(EventUpdatedEvent notification, CancellationToken ct)
    {
        // Любое обновление (включая цену) сбрасывает версию списка и детали
        await _cacheService.IncrementAsync(CacheConstants.EventsListVersionKey, ct);
        await _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
    }

    public async Task Handle(EventDeletedEvent notification, CancellationToken ct)
    {
        await _cacheService.IncrementAsync(CacheConstants.EventsListVersionKey, ct);
        await _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
    }

    // Изменение вместимости — только детали мероприятия
    public Task Handle(EventCapacityChangedEvent notification, CancellationToken ct)
        => _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);
}