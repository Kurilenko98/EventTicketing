using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace EventTicketing.Infrastructure.Auth
{
    public class JwtTokenGenerator : IJwtTokenGenerator
    {
        private readonly JwtSettings _jwtSettings;
        private readonly TimeProvider _timeProvider;

        public JwtTokenGenerator(IOptions<JwtSettings> jwtSettings, TimeProvider timeProvider)
        {
            _jwtSettings = jwtSettings.Value;
            _timeProvider = timeProvider;
        }

        public string GenerateToken(ApplicationUser user, IList<string> roles)
        {

            if (string.IsNullOrWhiteSpace(user.Email))
                throw new InvalidOperationException("User email is required for JWT generation.");

            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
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