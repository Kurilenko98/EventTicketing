namespace EventTicketing.Infrastructure.Persistence.Outbox;

public enum IdempotentRequestStatus
{
    Processing,
    Completed
}

public class IdempotentRequest
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Key { get; private set; } = null!;
    public string ResponseJson { get; private set; } = "{}";  // всегда валидный JSON
    public IdempotentRequestStatus Status { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset LockedUntil { get; private set; }

    public IdempotentRequest(string key, DateTimeOffset occurredAt, TimeSpan lockTimeout)
    {
        Key = key;
        Status = IdempotentRequestStatus.Processing;
        ResponseJson = "{}";
        OccurredAt = occurredAt;
        LockedUntil = occurredAt.Add(lockTimeout);
    }

    private IdempotentRequest() { }

    public void Complete(string responseJson)
    {
        if (string.IsNullOrWhiteSpace(responseJson))
            throw new ArgumentException("Response JSON cannot be empty.", nameof(responseJson));
        ResponseJson = responseJson;
        Status = IdempotentRequestStatus.Completed;
    }

    public bool CanBeRetried(DateTimeOffset now) =>
        Status == IdempotentRequestStatus.Processing && now > LockedUntil;

    public void ResetLock(DateTimeOffset now, TimeSpan lockTimeout)
    {
        OccurredAt = now;
        LockedUntil = now.Add(lockTimeout);
        Status = IdempotentRequestStatus.Processing;
        ResponseJson = "{}";
    }
}