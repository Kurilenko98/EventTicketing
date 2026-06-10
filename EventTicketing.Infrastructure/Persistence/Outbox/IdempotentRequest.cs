namespace EventTicketing.Infrastructure.Persistence.Outbox;

/// <summary>
/// Status of an idempotent request record.
/// </summary>
public enum IdempotentRequestStatus
{
    /// <summary>Processing is in progress.</summary>
    Processing,
    /// <summary>Processing has completed.</summary>
    Completed
}

/// <summary>
/// Stores the result of an idempotent command to prevent duplicate processing.
/// </summary>
public class IdempotentRequest
{
    /// <summary>Unique identifier.</summary>
    public Guid Id { get; private set; } = Guid.NewGuid();
    /// <summary>Compound key (userId:idempotencyKey).</summary>
    public string Key { get; private set; } = null!;
    /// <summary>Serialized JSON response of the completed operation.</summary>
    public string ResponseJson { get; private set; } = "{}";
    /// <summary>Current status.</summary>
    public IdempotentRequestStatus Status { get; private set; }
    /// <summary>Timestamp when the request was first recorded.</summary>
    public DateTimeOffset OccurredAt { get; private set; }
    /// <summary>Timestamp until which the record is locked for retry.</summary>
    public DateTimeOffset LockedUntil { get; private set; }

    /// <summary>
    /// Creates a new idempotent request in <see cref="IdempotentRequestStatus.Processing"/> status.
    /// </summary>
    public IdempotentRequest(string key, DateTimeOffset occurredAt, TimeSpan lockTimeout)
    {
        Key = key;
        Status = IdempotentRequestStatus.Processing;
        ResponseJson = "{}";
        OccurredAt = occurredAt;
        LockedUntil = occurredAt.Add(lockTimeout);
    }

    private IdempotentRequest() { }

    /// <summary>Marks the request as completed and stores the response.</summary>
    public void Complete(string responseJson)
    {
        if (string.IsNullOrWhiteSpace(responseJson))
            throw new ArgumentException("Response JSON cannot be empty.", nameof(responseJson));
        ResponseJson = responseJson;
        Status = IdempotentRequestStatus.Completed;
    }

    /// <summary>Determines whether the request can be retried based on the lock timeout.</summary>
    public bool CanBeRetried(DateTimeOffset now) =>
        Status == IdempotentRequestStatus.Processing && now > LockedUntil;

    /// <summary>Resets the lock for a retry attempt.</summary>
    public void ResetLock(DateTimeOffset now, TimeSpan lockTimeout)
    {
        OccurredAt = now;
        LockedUntil = now.Add(lockTimeout);
        Status = IdempotentRequestStatus.Processing;
        ResponseJson = "{}";
    }
}