namespace EventTicketing.Domain.Common;

/// <summary>
/// Assigns a stable string key to a domain event type so that it can be
/// serialized and deserialized by the outbox infrastructure.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class OutboxEventKeyAttribute : Attribute
{
    /// <summary>
    /// The unique event key used for serialization routing.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Initializes a new instance of the attribute with the specified key.
    /// </summary>
    /// <param name="key">The unique event key.</param>
    public OutboxEventKeyAttribute(string key) => Key = key;
}