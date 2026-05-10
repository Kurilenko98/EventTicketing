namespace EventTicketing.Domain.Entities;

public class IdempotentRequest
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Key { get; private set; } = null!;
    public string ResponseJson { get; private set; } = null!;
    public DateTime OccurredAt { get; private set; }

    public IdempotentRequest(string key, string responseJson, DateTime occurredAt)
    {
        Key = key;
        ResponseJson = responseJson;
        OccurredAt = occurredAt;
    }

    private IdempotentRequest() { }

    internal void UpdateResponseJson(string json)
    {
        ResponseJson = json;
    }
}