using EventTicketing.Domain.Events;
using MediatR;
using System.Reflection;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Outbox;

public static class EventTypeRegistry
{
    private static readonly Dictionary<string, (Type Type, Func<JsonElement, object>? Migrator)> _registry;
    private static readonly Dictionary<Type, string> _typeToKey;

    // Единые опции десериализации: не зависят от регистра, чтобы читать
    // сообщения, записанные как в PascalCase, так и в CamelCase.
    private static readonly JsonSerializerOptions _deserializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    static EventTypeRegistry()
    {
        _registry = new Dictionary<string, (Type, Func<JsonElement, object>?)>();
        _typeToKey = new Dictionary<Type, string>();

        try
        {
            var domainAssembly = typeof(BookingConfirmedEvent).Assembly; // вместо строки

            var eventTypes = domainAssembly.GetTypes()
                .Where(t => typeof(INotification).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface)
                .ToList();

            foreach (var type in eventTypes)
            {
                string key = type.Name.EndsWith("Event")
                    ? type.Name[..^5]
                    : type.Name;

                if (_registry.ContainsKey(key))
                    throw new InvalidOperationException(
                        $"Duplicate event key '{key}' found for types '{_registry[key].Type.FullName}' and '{type.FullName}'.");

                _registry[key] = (type, null);
                _typeToKey[type] = key;
            }

            RegisterMigrators();
        }
        catch (Exception ex)
        {
            throw new Exception("Critical error during EventTypeRegistry token initialization.", ex);
        }
    }

    private static void RegisterMigrators()
    {
        var migratorTypes = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => typeof(IEventMigrator).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface);

        foreach (var migratorType in migratorTypes)
        {
            var migrator = (IEventMigrator)Activator.CreateInstance(migratorType)!;

            if (_registry.TryGetValue(migrator.EventKey, out var entry))
            {
                _registry[migrator.EventKey] = (entry.Type, migrator.Migrate);
            }
        }
    }

    public static string GetKey(Type eventType)
    {
        if (!_typeToKey.TryGetValue(eventType, out string? key))
            throw new KeyNotFoundException(
                $"Event type '{eventType.Name}' is not registered. Ensure it implements INotification and is in the Domain assembly.");
        return key;
    }

    public static object Deserialize(string key, string jsonData)
    {
        if (!_registry.TryGetValue(key, out var entry))
            throw new KeyNotFoundException($"Outbox event key '{key}' is unknown.");

        if (entry.Migrator != null)
        {
            using var document = JsonDocument.Parse(jsonData);
            return entry.Migrator.Invoke(document.RootElement);
        }

        // Используем PropertyNameCaseInsensitive, чтобы корректно читать
        // как "MessageId" (PascalCase), так и "messageId" (CamelCase)
        object? result = JsonSerializer.Deserialize(jsonData, entry.Type, _deserializerOptions);
        return result ?? throw new InvalidOperationException($"Null result during deserialization of outbox key: {key}");
    }
}