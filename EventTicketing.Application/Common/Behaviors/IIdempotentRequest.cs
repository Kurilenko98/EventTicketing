using MediatR;

namespace EventTicketing.Application.Common.Behaviors;

/// <summary>
/// Base interface for requests that support idempotency. Carries a client-supplied key.
/// </summary>
public interface IIdempotentRequest
{
    /// <summary>
    /// The client-supplied idempotency key, typically a GUID.
    /// </summary>
    string IdempotencyKey { get; }
}

/// <summary>
/// Marker interface for idempotent commands without a return value.
/// </summary>
public interface IIdempotentCommand : IIdempotentCommand<Unit> { }

/// <summary>
/// Marker interface for idempotent commands that return a value.
/// </summary>
/// <typeparam name="TResponse">The type of the response.</typeparam>
public interface IIdempotentCommand<out TResponse> : IIdempotentRequest { }