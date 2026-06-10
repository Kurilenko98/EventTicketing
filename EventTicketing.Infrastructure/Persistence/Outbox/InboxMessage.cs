namespace EventTicketing.Infrastructure.Persistence.Outbox
{
    /// <summary>
    /// Records that a specific domain event has been handled by a specific handler,
    /// ensuring exactly-once processing.
    /// </summary>
    public class InboxMessage
    {
        /// <summary>The unique identifier of the domain event.</summary>
        public Guid MessageId { get; private set; }
        /// <summary>The fully qualified name of the handler type.</summary>
        public string HandlerType { get; private set; } = null!;
        /// <summary>Timestamp when the event was processed.</summary>
        public DateTimeOffset ProcessedAt { get; private set; }

        /// <summary>Creates a new inbox record.</summary>
        public InboxMessage(Guid messageId, string handlerType, DateTimeOffset processedAt)
        {
            MessageId = messageId;
            HandlerType = handlerType;
            ProcessedAt = processedAt;
        }

        private InboxMessage() { }
    }
}