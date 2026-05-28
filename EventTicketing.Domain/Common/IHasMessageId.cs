namespace EventTicketing.Domain.Common;

public interface IHasMessageId
{
    Guid MessageId { get; init; }
}