using EventTicketing.Domain.Events;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Outbox
{
    public static class EventTypeRegistry
    {
        private static readonly Dictionary<string, (Type Type, Func<JsonElement, object>? Migrator)> _registry = new()
{
    { "BookingConfirmed",      (typeof(BookingConfirmedEvent),    null) },
    { "BookingCancelled",     (typeof(BookingCancelledEvent),   null) },
    { "BookingExpired",       (typeof(BookingExpiredEvent),     null) },
    { "EventCapacityChanged", (typeof(EventCapacityChangedEvent), null) },
    { "EventCreated", (typeof(EventCreatedEvent), null) },
{ "EventUpdated", (typeof(EventUpdatedEvent), null) },
{ "EventDeleted", (typeof(EventDeletedEvent), null) },
};

        private static readonly Dictionary<Type, string> _typeToKey =
    _registry.ToDictionary(kvp => kvp.Value.Type, kvp => kvp.Key);

        public static string GetKey(Type eventType)
        {
            return !_typeToKey.TryGetValue(eventType, out string? key)
                ? throw new KeyNotFoundException($"Event type '{eventType.Name}' is not registered. Update EventTypeRegistry.")
                : key;
        }

        public static object Deserialize(string key, string jsonData)
        {
            if (!_registry.TryGetValue(key, out var entry))
            {
                throw new KeyNotFoundException($"Outbox event key '{key}' is unknown.");
            }

            using var doc = JsonDocument.Parse(jsonData);
            var root = doc.RootElement;

            if (entry.Migrator != null)
            {
                return entry.Migrator(root);
            }

            object? result = JsonSerializer.Deserialize(jsonData, entry.Type);
            return result ?? throw new InvalidOperationException($"Null result during deserialization of {key}");
        }
    }
}
