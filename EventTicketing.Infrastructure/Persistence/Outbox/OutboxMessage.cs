namespace EventTicketing.Infrastructure.Persistence.Outbox;

public class OutboxMessage
{
    public Guid Id { get; private set; }
    public string Type { get; private set; } = null!;
    public string Data { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public string? Error { get; private set; }
    public int RetryCount { get; private set; }

    public const int MaxErrorLength = 2000;
    public const int MaxRetryCount = 3;

    public OutboxMessageStatus Status { get; private set; } = OutboxMessageStatus.Pending;
    public DateTimeOffset? ProcessingStartedAt { get; private set; }

    public OutboxMessage(Guid id, string type, string data, DateTimeOffset createdAt)
    {
        Id = id;
        Type = type;
        Data = data;
        CreatedAt = createdAt;
        Status = OutboxMessageStatus.Pending;
    }

    private OutboxMessage() { }

    public void MarkAsProcessing(DateTimeOffset now)
    {
        Status = OutboxMessageStatus.Processing;
        ProcessingStartedAt = now;
    }

    public void MarkAsProcessed(DateTimeOffset now)
    {
        ProcessedAt = now;
        Status = OutboxMessageStatus.Processed;
    }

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