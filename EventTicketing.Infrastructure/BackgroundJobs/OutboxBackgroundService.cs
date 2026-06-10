using EventTicketing.Infrastructure.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventTicketing.Infrastructure.BackgroundJobs;

/// <summary>
/// Background service that periodically triggers the <see cref="OutboxProcessorJob"/>
/// to publish pending outbox messages.
/// </summary>
public class OutboxBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxBackgroundService> _logger;
    private readonly TimeSpan _period;

    /// <summary>
    /// Initializes the service with the configured polling interval.
    /// </summary>
    public OutboxBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<OutboxBackgroundService> logger,
        IOptions<BackgroundServicesOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _period = TimeSpan.FromSeconds(options.Value.OutboxProcessingIntervalSeconds);
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OutboxBackgroundService started with interval: {Interval}s.", _period.TotalSeconds);

        using var timer = new PeriodicTimer(_period);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var job = scope.ServiceProvider.GetRequiredService<OutboxProcessorJob>();

                    await job.ProcessAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Outbox background worker encountered a processing error.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal exit when the timer is cancelled.
        }

        _logger.LogInformation("OutboxBackgroundService successfully stopped.");
    }
}