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

    public OutboxMessage(string type, string data, TimeProvider timeProvider)
    {
        Id = Guid.NewGuid();
        Type = type;
        Data = data;
        CreatedAt = timeProvider.GetUtcNow();
        RetryCount = 0;
    }

    private OutboxMessage() { }

    public void MarkAsProcessed(TimeProvider timeProvider)
    {
        ProcessedAt = timeProvider.GetUtcNow();
        Error = null;
        LastErrorMessage = null;
    }

    public void MarkAsFailed(string error)
    {
        Error = error;
        LastErrorMessage = error;
        RetryCount++;
    }
}