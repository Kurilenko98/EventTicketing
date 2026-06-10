using System.ComponentModel.DataAnnotations;

namespace EventTicketing.Infrastructure.Options;

/// <summary>
/// Configuration for background service polling intervals.
/// </summary>
public sealed class BackgroundServicesOptions
{
    /// <summary>
    /// The configuration section name.
    /// </summary>
    public const string SectionName = "BackgroundServices";

    /// <summary>
    /// Interval in seconds between expired booking processing cycles.
    /// </summary>
    [Range(1, 86400, ErrorMessage = "Interval must be between 1 second and 1 day.")]
    public int BookingExpiryIntervalSeconds { get; init; } = 10;

    /// <summary>
    /// Interval in seconds between outbox message processing cycles.
    /// </summary>
    [Range(1, 86400, ErrorMessage = "Interval must be between 1 second and 1 day.")]
    public int OutboxProcessingIntervalSeconds { get; init; } = 2;
}