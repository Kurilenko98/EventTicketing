namespace EventTicketing.Infrastructure.Outbox;

/// <summary>
/// Maps domain event types to stable string keys and deserializes outbox payloads.
/// </summary>
public interface IEventTypeRegistry
{
    /// <summary>
    /// Returns the stable key for the given domain event type.
    /// </summary>
    string GetKey(Type eventType);

    /// <summary>
    /// Deserializes a JSON payload into a domain event instance of the type
    /// registered under <paramref name="key"/>.
    /// </summary>
    object Deserialize(string key, string jsonData);
}