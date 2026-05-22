using System;

namespace EventTicketing.Infrastructure.Persistence.Outbox;

public class OutboxMessage
{
    public Guid Id { get; private set; }
    public string Type { get; private set; } = null!;
    public string Data { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public string? Error { get; private set; } = null!;
    public int RetryCount { get; private set; }
    public string Status { get; private set; } = OutboxStatus.Pending;
    public DateTimeOffset? ProcessingStartedAt { get; private set; }

    public OutboxMessage(string type, string data, DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        Type = type;
        Data = data;
        CreatedAt = createdAt;
        Status = OutboxStatus.Pending;
    }

    private OutboxMessage() { }

    public void MarkAsProcessing(DateTimeOffset now)
    {
        Status = OutboxStatus.Processing;
        ProcessingStartedAt = now;
    }

    public void MarkAsProcessed(DateTimeOffset now)
    {
        ProcessedAt = now;
        Status = OutboxStatus.Processed;
    }

    public void MarkAsFailed(string error)
    {
        Status = OutboxStatus.Pending;
        ProcessingStartedAt = null;
        Error = Truncate(error, 2000);
        RetryCount++;
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];

}