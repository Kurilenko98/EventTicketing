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

    public OutboxMessageStatus Status { get; private set; } = OutboxMessageStatus.Pending;
    public DateTimeOffset? ProcessingStartedAt { get; private set; }

    public OutboxMessage(string type, string data, DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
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

    public void MarkAsFailed(string error)
    {
        Status = OutboxMessageStatus.Pending;
        ProcessingStartedAt = null;
        Error = Truncate(error, MaxErrorLength);
        RetryCount++;
    }
    internal void SetData(string data)
    {
        Data = data ?? throw new ArgumentNullException(nameof(data));
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}