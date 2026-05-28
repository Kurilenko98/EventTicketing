using System.ComponentModel.DataAnnotations;

namespace EventTicketing.Infrastructure.Configurations;

public sealed class ConcurrencyRetryOptions
{
    public const string Position = "Resilience:ConcurrencyRetry";

    [Required]
    [Range(1, 10, ErrorMessage = "Retry count must be between 1 and 10.")]
    public int MaxRetryAttempts { get; set; } = 3;

    [Required]
    [Range(10, 5000, ErrorMessage = "Base delay must be between 10 and 5000 ms.")]
    public int DelayMilliseconds { get; set; } = 100;
}