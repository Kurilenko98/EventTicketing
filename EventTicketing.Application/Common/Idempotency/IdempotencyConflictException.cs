namespace EventTicketing.Application.Common.Idempotency;

/// <summary>
/// Thrown when a request with the specified idempotency key is already in
/// progress and cannot be retried yet.
/// </summary>
public class IdempotencyConflictException : Exception
{
    /// <summary>
    /// The conflicting idempotency key.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Initializes a new instance with the conflicting key.
    /// </summary>
    /// <param name="key">The idempotency key that caused the conflict.</param>
    public IdempotencyConflictException(string key)
        : base($"Request with idempotency key '{key}' is already in progress.")
    {
        Key = key;
    }
}