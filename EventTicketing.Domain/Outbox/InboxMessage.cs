namespace EventTicketing.Domain.Outbox;

public class InboxMessage
{
    public Guid Id { get; private set; } // соответствует Id обработанного OutboxMessage
    public string MessageType { get; private set; } = null!;
    public DateTimeOffset ProcessedAt { get; private set; }

    public InboxMessage(Guid messageId, string messageType, DateTimeOffset processedAt)
    {
        Id = messageId;
        MessageType = messageType;
        ProcessedAt = processedAt;
    }

    private InboxMessage() { }
}