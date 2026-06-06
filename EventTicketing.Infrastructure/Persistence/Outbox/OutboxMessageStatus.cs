namespace EventTicketing.Infrastructure.Persistence.Outbox;

public enum OutboxMessageStatus
{
    Pending,
    Processing,
    Processed,
    Dead
}