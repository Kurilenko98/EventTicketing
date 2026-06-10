using EventTicketing.Application.Common.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace EventTicketing.Infrastructure.Identity;

/// <summary>
/// The application's user entity, extending ASP.NET Core Identity.
/// </summary>
public class ApplicationUser : IdentityUser<Guid>, IApplicationUser
{
    /// <summary>
    /// The user's full name.
    /// </summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// Timestamp when the account was created.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }
}