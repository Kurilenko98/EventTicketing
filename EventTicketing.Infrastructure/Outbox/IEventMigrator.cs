using System.Text.Json;

namespace EventTicketing.Infrastructure.Outbox;

public interface IEventMigrator
{
    string EventKey { get; }
    object Migrate(JsonElement jsonElement);
}