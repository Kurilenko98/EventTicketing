using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.BackgroundJobs;

public class BookingExpiryJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BookingExpiryJob> _logger;
    private readonly TimeProvider _timeProvider;

    public BookingExpiryJob(IServiceScopeFactory scopeFactory, ILogger<BookingExpiryJob> logger, TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task ProcessExpiredBookingsAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = _timeProvider.GetUtcNow();
        var expiredIds = await context.Set<Booking>()
            .Where(b => b.Status == BookingStatus.Pending && b.ExpiresAt < now)
            .Select(b => b.Id)
            .Take(100)
            .ToListAsync(ct);

        foreach (var id in expiredIds)
        {
            try
            {
                await mediator.Send(new ExpireBookingCommand(id), ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to expire booking {BookingId}", id);
            }
        }

        if (expiredIds.Count > 0)
            _logger.LogInformation("Processed {Count} expired bookings.", expiredIds.Count);
    }
}