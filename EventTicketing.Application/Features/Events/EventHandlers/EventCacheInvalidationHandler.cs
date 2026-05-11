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

    // Структурные изменения — инвалидируем и список, и детали
    public Task Handle(EventCreatedEvent notification, CancellationToken ct) =>
        InvalidateFullEventData(notification.EventId, ct);

    public Task Handle(EventUpdatedEvent notification, CancellationToken ct) =>
        InvalidateFullEventData(notification.EventId, ct);

    public Task Handle(EventDeletedEvent notification, CancellationToken ct) =>
        InvalidateFullEventData(notification.EventId, ct);

    // Изменение вместимости — только детали мероприятия
    public Task Handle(EventCapacityChangedEvent notification, CancellationToken ct) =>
        _cacheService.InvalidateTagAsync($"events:{notification.EventId}", ct);

    private async Task InvalidateFullEventData(Guid eventId, CancellationToken ct)
    {
        await _cacheService.InvalidateTagAsync($"events:{eventId}", ct);
        await _cacheService.InvalidateTagAsync(CacheConstants.EventsListTag, ct);
    }
}