namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Represents the currently authenticated user.
/// </summary>
public interface IApplicationUser
{
    /// <summary>
    /// The unique identifier of the user.
    /// </summary>
    Guid Id { get; }

    /// <summary>
    /// The user's email address.
    /// </summary>
    string? Email { get; }
}