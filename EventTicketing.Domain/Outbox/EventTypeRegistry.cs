using EventTicketing.Domain.Events;
using System.Text.Json;

namespace EventTicketing.Domain.Outbox;

public static class EventTypeRegistry
{
    private static readonly Dictionary<string, (Type Type, Func<JsonElement, object>? Migrator)> _registry = new()
{
    { "BookingConfirmed",      (typeof(Events.BookingConfirmedEvent),    null) },
    { "BookingCancelled",     (typeof(Events.BookingCancelledEvent),   null) },
    { "BookingExpired",       (typeof(Events.BookingExpiredEvent),     null) },
    { "EventCapacityChanged", (typeof(Events.EventCapacityChangedEvent), null) },
    { "EventCreated", (typeof(EventCreatedEvent), null) },
{ "EventUpdated", (typeof(EventUpdatedEvent), null) },
{ "EventDeleted", (typeof(EventDeletedEvent), null) },
};

    private static readonly IReadOnlyDictionary<Type, string> _typeToKey =
        _registry.ToDictionary(kvp => kvp.Value.Type, kvp => kvp.Key);

    public static string GetKey(Type eventType)
    {
        if (!_typeToKey.TryGetValue(eventType, out var key))
            throw new KeyNotFoundException($"Event type '{eventType.Name}' is not registered. Update EventTypeRegistry.");
        return key;
    }

    public static object Deserialize(string key, string jsonData)
    {
        if (!_registry.TryGetValue(key, out var entry))
            throw new KeyNotFoundException($"Outbox event key '{key}' is unknown.");

        using var doc = JsonDocument.Parse(jsonData);
        var root = doc.RootElement;

        if (entry.Migrator != null)
        {
            return entry.Migrator(root);
        }

        var result = JsonSerializer.Deserialize(jsonData, entry.Type);
        return result ?? throw new InvalidOperationException($"Null result during deserialization of {key}");
    }
}