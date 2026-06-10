using EventTicketing.Application.Common.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace EventTicketing.Infrastructure.Auth
{
    /// <summary>
    /// Generates a JWT for an authenticated user.
    /// </summary>
    public class JwtTokenGenerator : IJwtTokenGenerator
    {
        private readonly JwtSettings _jwtSettings;
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance with JWT settings and time provider.
        /// </summary>
        public JwtTokenGenerator(IOptions<JwtSettings> jwtSettings, TimeProvider timeProvider)
        {
            _jwtSettings = jwtSettings.Value;
            _timeProvider = timeProvider;
        }

        /// <inheritdoc/>
        public string GenerateToken(IApplicationUser user, IList<string> roles)
        {
            if (string.IsNullOrWhiteSpace(user.Email))
                throw new InvalidOperationException("User email is required for JWT generation.");

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new(JwtRegisteredClaimNames.Email, user.Email),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };
            claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Key));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var token = new JwtSecurityToken(
                issuer: _jwtSettings.Issuer,
                audience: _jwtSettings.Audience,
                claims: claims,
                expires: now.AddMinutes(_jwtSettings.ExpireMinutes),
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}