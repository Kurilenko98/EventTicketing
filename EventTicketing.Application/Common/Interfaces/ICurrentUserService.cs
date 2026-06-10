namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Provides information about the currently authenticated user.
/// </summary>
public interface ICurrentUserService
{
    /// <summary>
    /// The user identifier. Returns <see cref="Guid.Empty"/> when the user is
    /// not authenticated. Use <see cref="GetRequiredUserId"/> to enforce
    /// authentication.
    /// </summary>
    Guid UserId { get; }

    /// <summary>
    /// Indicates whether the current request is authenticated.
    /// </summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// Checks if the current user belongs to the specified role.
    /// </summary>
    bool IsInRole(string role);

    /// <summary>
    /// Returns the user identifier, throwing <see cref="UnauthorizedAccessException"/>
    /// if the user is not authenticated.
    /// </summary>
    Guid GetRequiredUserId();
}