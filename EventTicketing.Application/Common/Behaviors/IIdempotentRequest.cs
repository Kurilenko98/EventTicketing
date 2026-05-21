namespace EventTicketing.Application.Common.Behaviors;

/// <summary>Base interface for queries that support idempotency.</summary>
public interface IIdempotentRequest
{
    string IdempotencyKey { get; }
}

/// <summary>Marker interface for idempotent commands without a return value.</summary>
public interface IIdempotentCommand : IIdempotentRequest { }

/// <summary>Marker interface for idempotent commands with a return value.</summary>
public interface IIdempotentCommand<out TResponse> : IIdempotentRequest { }