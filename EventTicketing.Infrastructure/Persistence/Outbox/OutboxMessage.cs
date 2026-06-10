namespace EventTicketing.Infrastructure.Persistence.Outbox;

/// <summary>
/// Represents a domain event stored in the outbox for reliable publishing.
/// </summary>
public class OutboxMessage
{
    /// <summary>Unique identifier of the outbox message (matches the domain event's MessageId).</summary>
    public Guid Id { get; private set; }
    /// <summary>The event type key as registered in the event type registry.</summary>
    public string Type { get; private set; } = null!;
    /// <summary>Serialized JSON payload of the domain event.</summary>
    public string Data { get; private set; } = null!;
    /// <summary>Timestamp when the message was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; }
    /// <summary>Timestamp when the message was successfully processed.</summary>
    public DateTimeOffset? ProcessedAt { get; private set; }
    /// <summary>Error details if processing failed.</summary>
    public string? Error { get; private set; }
    /// <summary>Number of processing attempts so far.</summary>
    public int RetryCount { get; private set; }

    /// <summary>Maximum length of the <see cref="Error"/> field.</summary>
    public const int MaxErrorLength = 2000;
    /// <summary>Maximum number of retries before the message is moved to Dead status.</summary>
    public const int MaxRetryCount = 3;

    /// <summary>Current status of the message.</summary>
    public OutboxMessageStatus Status { get; private set; } = OutboxMessageStatus.Pending;
    /// <summary>Timestamp when the current processing attempt started.</summary>
    public DateTimeOffset? ProcessingStartedAt { get; private set; }

    /// <summary>
    /// Creates a new outbox message in <see cref="OutboxMessageStatus.Pending"/> status.
    /// </summary>
    public OutboxMessage(Guid id, string type, string data, DateTimeOffset createdAt)
    {
        Id = id;
        Type = type;
        Data = data;
        CreatedAt = createdAt;
        Status = OutboxMessageStatus.Pending;
    }

    private OutboxMessage() { }

    /// <summary>Transitions the message to <see cref="OutboxMessageStatus.Processing"/>.</summary>
    public void MarkAsProcessing(DateTimeOffset now)
    {
        Status = OutboxMessageStatus.Processing;
        ProcessingStartedAt = now;
    }

    /// <summary>Transitions the message to <see cref="OutboxMessageStatus.Processed"/>.</summary>
    public void MarkAsProcessed(DateTimeOffset now)
    {
        ProcessedAt = now;
        Status = OutboxMessageStatus.Processed;
    }

    /// <summary>
    /// Marks the message as failed. Increments <see cref="RetryCount"/>; if the
    /// maximum is reached, transitions to <see cref="OutboxMessageStatus.Dead"/>.
    /// Otherwise, resets to <see cref="OutboxMessageStatus.Pending"/>.
    /// </summary>
    public void MarkAsFailed(string? error)
    {
        Error = Truncate(error, MaxErrorLength);
        RetryCount++;

        if (RetryCount >= MaxRetryCount)
        {
            Status = OutboxMessageStatus.Dead;
            ProcessingStartedAt = null;
        }
        else
        {
            Status = OutboxMessageStatus.Pending;
            ProcessingStartedAt = null;
        }
    }

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}