namespace EventTicketing.Infrastructure.Auth
{
    /// <summary>
    /// Configuration settings for JWT generation and validation.
    /// </summary>
    public class JwtSettings
    {
        /// <summary>
        /// The configuration section name.
        /// </summary>
        public const string SectionName = "Jwt";

        /// <summary>
        /// The secret signing key (minimum 32 characters).
        /// </summary>
        public required string Key { get; init; }

        /// <summary>
        /// The token issuer.
        /// </summary>
        public required string Issuer { get; init; }

        /// <summary>
        /// The intended token audience.
        /// </summary>
        public required string Audience { get; init; }

        /// <summary>
        /// Token lifetime in minutes.
        /// </summary>
        public required int ExpireMinutes { get; init; }
    }
}