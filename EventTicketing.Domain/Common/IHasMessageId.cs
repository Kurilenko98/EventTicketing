namespace EventTicketing.Domain.Common;

/// <summary>
/// Implemented by domain events that carry a unique message identifier for
/// inbox deduplication.
/// </summary>
public interface IHasMessageId
{
    /// <summary>
    /// The unique identifier of this message instance.
    /// </summary>
    Guid MessageId { get; init; }
}