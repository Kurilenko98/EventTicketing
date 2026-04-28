using MediatR;

namespace EventTicketing.Application.Common.Behaviors;

/// <summary>
/// Marker interface for commands that require optimistic concurrency retry.
/// </summary>
public interface IConcurrentCommand : IBaseRequest { }