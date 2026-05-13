namespace EventTicketing.Domain.Outbox;

public class InboxMessage
{
    public Guid MessageId { get; private set; }      // ID сообщения из Outbox
    public string HandlerType { get; private set; } = null!; // полное имя типа обработчика
    public DateTimeOffset ProcessedAt { get; private set; }

    public InboxMessage(Guid messageId, string handlerType, DateTimeOffset processedAt)
    {
        MessageId = messageId;
        HandlerType = handlerType;
        ProcessedAt = processedAt;
    }

    private InboxMessage() { }
}