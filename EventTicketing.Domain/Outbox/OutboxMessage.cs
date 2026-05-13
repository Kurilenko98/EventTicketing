namespace EventTicketing.Domain.Outbox;

public class OutboxMessage
{
    public Guid Id { get; private set; }
    public string Type { get; private set; } = null!;
    public string Data { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public string? Error { get; private set; } = null!;
    public string? LastErrorMessage { get; private set; } = null!;
    public int RetryCount { get; private set; }

    // Новые поля
    public string Status { get; private set; } = OutboxStatus.Pending;
    public DateTimeOffset? ProcessingStartedAt { get; private set; }

    public OutboxMessage(string type, string data, TimeProvider timeProvider)
    {
        Id = Guid.NewGuid();
        Type = type;
        Data = data;
        CreatedAt = timeProvider.GetUtcNow();
        RetryCount = 0;
        Status = OutboxStatus.Pending;

    }

    private OutboxMessage() { }

    public void MarkAsProcessing(TimeProvider timeProvider)
    {
        Status = OutboxStatus.Processing;
        ProcessingStartedAt = timeProvider.GetUtcNow();
    }

    public void MarkAsProcessed(TimeProvider timeProvider)
    {
        ProcessedAt = timeProvider.GetUtcNow();
        Status = OutboxStatus.Processed;
        LastErrorMessage = null;
    }

    public void MarkAsFailed(string error)
    {
        Status = OutboxStatus.Pending;
        ProcessingStartedAt = null;
        Error = Truncate(error, 2000);
        LastErrorMessage = Truncate(error, 2000);
        RetryCount++;
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];

}