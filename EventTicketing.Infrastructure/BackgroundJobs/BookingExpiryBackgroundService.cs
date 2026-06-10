using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Infrastructure.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventTicketing.Infrastructure.BackgroundJobs;

/// <summary>
/// Background service that periodically triggers the expiration of pending bookings
/// via <see cref="IBookingExpiryService"/>.
/// </summary>
public class BookingExpiryBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BookingExpiryBackgroundService> _logger;
    private readonly TimeSpan _period;

    /// <summary>
    /// Initializes the service with the configured polling interval.
    /// </summary>
    public BookingExpiryBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<BookingExpiryBackgroundService> logger,
        IOptions<BackgroundServicesOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _period = TimeSpan.FromSeconds(options.Value.BookingExpiryIntervalSeconds);
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BookingExpiryBackgroundService started with interval: {Interval}s.", _period.TotalSeconds);

        using var timer = new PeriodicTimer(_period);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var expiryService = scope.ServiceProvider.GetRequiredService<IBookingExpiryService>();

                    await expiryService.ProcessExpiredBookingsAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "An unhandled exception occurred while processing expired bookings.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal exit when the timer is cancelled.
        }

        _logger.LogInformation("BookingExpiryBackgroundService successfully stopped.");
    }
}