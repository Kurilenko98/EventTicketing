namespace EventTicketing.Infrastructure.Persistence.Outbox;

/// <summary>
/// Lifecycle status of an outbox message.
/// </summary>
public enum OutboxMessageStatus
{
    /// <summary>Waiting for processing.</summary>
    Pending,
    /// <summary>Currently being processed by a worker.</summary>
    Processing,
    /// <summary>Successfully processed.</summary>
    Processed,
    /// <summary>Permanently failed after maximum retries.</summary>
    Dead
}