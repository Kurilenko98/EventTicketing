namespace EventTicketing.Application.Common.Idempotency;

public record IdempotentResult
{
    public bool Started { get; init; }
    public bool Conflict { get; init; }
    public object? ExistingResponse { get; init; }

    public static IdempotentResult ForStart() => new() { Started = true };
    public static IdempotentResult ForConflict() => new() { Conflict = true };
    public static IdempotentResult ForExisting(object response) => new() { ExistingResponse = response };
}