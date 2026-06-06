using System.ComponentModel.DataAnnotations;

namespace EventTicketing.Infrastructure.Options;

public sealed class BackgroundServicesOptions
{
    public const string SectionName = "BackgroundServices";

    [Range(1, 86400, ErrorMessage = "Interval must be between 1 second and 1 day.")]
    public int BookingExpiryIntervalSeconds { get; init; } = 10;

    [Range(1, 86400, ErrorMessage = "Interval must be between 1 second and 1 day.")]
    public int OutboxProcessingIntervalSeconds { get; init; } = 2;
}