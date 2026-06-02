using MediatR;

namespace EventTicketing.Application.Common.Behaviors;

/// <summary>Base interface for requests that support idempotency.</summary>
public interface IIdempotentRequest
{
    string IdempotencyKey { get; }
}

/// <summary>Marker interface for idempotent commands without a return value.</summary>
public interface IIdempotentCommand : IIdempotentCommand<Unit> { }

/// <summary>Marker interface for idempotent commands with a return value.</summary>
public interface IIdempotentCommand<out TResponse> : IIdempotentRequest { }