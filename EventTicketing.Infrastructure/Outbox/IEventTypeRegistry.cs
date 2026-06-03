namespace EventTicketing.Infrastructure.Outbox;

public interface IEventTypeRegistry
{
    string GetKey(Type eventType);
    object Deserialize(string key, string jsonData);
}