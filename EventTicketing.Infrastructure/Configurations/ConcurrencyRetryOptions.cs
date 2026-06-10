using System.ComponentModel.DataAnnotations;

namespace EventTicketing.Infrastructure.Configurations;

/// <summary>
/// Options for the concurrency retry policy used by <see cref="Behaviors.IdempotentTransactionBehavior{TRequest,TResponse}"/>.
/// </summary>
public sealed class ConcurrencyRetryOptions
{
    /// <summary>
    /// The configuration section path.
    /// </summary>
    public const string Position = "Resilience:ConcurrencyRetry";

    /// <summary>
    /// Maximum number of retry attempts on concurrency conflict.
    /// </summary>
    [Required]
    [Range(1, 10, ErrorMessage = "Retry count must be between 1 and 10.")]
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>
    /// Base delay between retries in milliseconds.
    /// </summary>
    [Required]
    [Range(10, 5000, ErrorMessage = "Base delay must be between 10 and 5000 ms.")]
    public int DelayMilliseconds { get; set; } = 100;
}