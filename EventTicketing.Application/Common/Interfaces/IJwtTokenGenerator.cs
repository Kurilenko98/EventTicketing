namespace EventTicketing.Application.Common.Interfaces
{
    /// <summary>
    /// Generates a JWT for the specified user and roles.
    /// </summary>
    public interface IJwtTokenGenerator
    {
        /// <summary>
        /// Creates a signed JWT containing the user's identity and role claims.
        /// </summary>
        /// <param name="user">The application user.</param>
        /// <param name="roles">The roles assigned to the user.</param>
        /// <returns>A compact serialized JWT.</returns>
        string GenerateToken(IApplicationUser user, IList<string> roles);
    }
}