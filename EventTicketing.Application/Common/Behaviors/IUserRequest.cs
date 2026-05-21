namespace EventTicketing.Application.Common.Behaviors;

/// <summary>
/// Marker interface for commands that require user ownership verification.
/// </summary>
public interface IUserRequest
{
    Guid UserId { get; }
}