using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Events;
using MediatR;

namespace EventTicketing.Application.Features.Bookings.EventHandlers;

public class BookingExpiredEventHandler : INotificationHandler<BookingExpiredEvent>
{
    private readonly ICacheService _cacheService;

    public BookingExpiredEventHandler(ICacheService cacheService) => _cacheService = cacheService;

    public async Task Handle(BookingExpiredEvent notification, CancellationToken ct)
    {
        var tasks = notification.AffectedEventIds
            .Select(eventId => _cacheService.InvalidateTagAsync($"events:{eventId}", ct));
        await Task.WhenAll(tasks);
    }
}