namespace EventTicketing.Domain.Constants;

/// <summary>
/// Well-known role names used for authorization checks.
/// </summary>
public static class Roles
{
    /// <summary>
    /// System administrator with full access.
    /// </summary>
    public const string Admin = "Admin";

    /// <summary>
    /// Event organizer who can manage their own events.
    /// </summary>
    public const string Organizer = "Organizer";

    /// <summary>
    /// Default role for registered customers.
    /// </summary>
    public const string Customer = "Customer";
}