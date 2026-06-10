using System.Text.Json;

namespace EventTicketing.Infrastructure.Outbox;

/// <summary>
/// Allows migration of older event payloads to the current schema.
/// </summary>
public interface IEventMigrator
{
    /// <summary>The event key this migrator handles.</summary>
    string EventKey { get; }

    /// <summary>
    /// Migrates a <see cref="JsonElement"/> to the target domain event type.
    /// </summary>
    object Migrate(JsonElement jsonElement);
}