using EventTicketing.Domain.Common;
using MediatR;
using System.Reflection;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Outbox;

/// <summary>
/// Registry that scans the domain assembly for types decorated with
/// <see cref="OutboxEventKeyAttribute"/> and provides bidirectional mapping
/// between type and string key, as well as deserialization with optional migration.
/// </summary>
public sealed class EventTypeRegistry : IEventTypeRegistry
{
    private readonly Dictionary<string, Type> _keyToType = new();
    private readonly Dictionary<Type, string> _typeToKey = new();
    private readonly Dictionary<string, Func<JsonElement, object>> _migrators = new();
    private readonly JsonSerializerOptions _options;

    /// <summary>
    /// Initializes the registry by scanning the domain assembly for
    /// <see cref="INotification"/> types carrying <see cref="OutboxEventKeyAttribute"/>.
    /// </summary>
    public EventTypeRegistry(
        JsonSerializerOptions options,
        IEnumerable<IEventMigrator> migrators)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        ArgumentNullException.ThrowIfNull(migrators);

        var domainAssembly = typeof(OutboxEventKeyAttribute).Assembly;

        var eventTypes = domainAssembly.GetTypes()
            .Where(t => typeof(INotification).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface);

        foreach (var type in eventTypes)
        {
            var attr = type.GetCustomAttribute<OutboxEventKeyAttribute>();
            if (attr is null)
                throw new InvalidOperationException(
                    $"Domain event type '{type.FullName}' is missing required [OutboxEventKey] attribute.");

            if (_keyToType.TryGetValue(attr.Key, out var existingType))
                throw new InvalidOperationException(
                    $"Duplicate OutboxEventKey '{attr.Key}' detected for types '{existingType.FullName}' and '{type.FullName}'.");

            _keyToType[attr.Key] = type;
            _typeToKey[type] = attr.Key;
        }

        foreach (var migrator in migrators)
        {
            if (!_keyToType.ContainsKey(migrator.EventKey))
                throw new InvalidOperationException(
                    $"Migrator '{migrator.GetType().FullName}' targets an unknown EventKey '{migrator.EventKey}'.");

            if (_migrators.ContainsKey(migrator.EventKey))
                throw new InvalidOperationException(
                    $"Duplicate migrator registration detected for EventKey '{migrator.EventKey}'.");

            _migrators[migrator.EventKey] = migrator.Migrate;
        }
    }

    /// <inheritdoc/>
    public string GetKey(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);

        if (!_typeToKey.TryGetValue(eventType, out var key))
            throw new KeyNotFoundException(
                $"Event type '{eventType.FullName}' is not registered or missing [OutboxEventKey] attribute.");

        return key;
    }

    /// <inheritdoc/>
    public object Deserialize(string key, string jsonData)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Outbox event key cannot be null or whitespace.", nameof(key));
        if (string.IsNullOrWhiteSpace(jsonData))
            throw new ArgumentException("JSON payload cannot be null or whitespace.", nameof(jsonData));

        if (!_keyToType.TryGetValue(key, out var type))
            throw new KeyNotFoundException($"Outbox event key '{key}' is unknown to the registry.");

        if (_migrators.TryGetValue(key, out var migrateFunc))
        {
            using var document = JsonDocument.Parse(jsonData);
            return migrateFunc(document.RootElement);
        }

        var result = JsonSerializer.Deserialize(jsonData, type, _options);
        return result ?? throw new InvalidOperationException($"Deserialization returned null for event key '{key}'.");
    }
}