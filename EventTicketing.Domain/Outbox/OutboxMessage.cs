namespace EventTicketing.Domain.Outbox;

public class OutboxMessage
{
    public Guid Id { get; private set; }
    public string Type { get; private set; }        // Полное имя типа события/команды
    public string Data { get; private set; }        // JSON-сериализованные данные
    public DateTime CreatedAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }
    public string? Error { get; private set; }
    public int RetryCount { get; private set; }

    public OutboxMessage(string type, string data)
    {
        Id = Guid.NewGuid();
        Type = type;
        Data = data;
        CreatedAt = DateTime.UtcNow;
        RetryCount = 0;
    }

    private OutboxMessage() { } // для EF Core

    public void MarkAsProcessed()
    {
        ProcessedAt = DateTime.UtcNow;
        Error = null;
    }

    public void MarkAsFailed(string error)
    {
        Error = error;
        RetryCount++;
    }
}