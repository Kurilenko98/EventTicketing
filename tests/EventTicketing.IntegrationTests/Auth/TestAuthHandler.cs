using EventTicketing.Domain.Constants;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace EventTicketing.IntegrationTests.Auth;

public class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Test";

    public TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // UserId
        string userId;
        if (Request.Headers.TryGetValue("X-User-Id", out var userIdHeader))
            userId = userIdHeader.ToString();
        else
            userId = Guid.NewGuid().ToString();

        // Roles
        var roles = new List<string> { Roles.Customer };
        if (Request.Headers.TryGetValue("X-Roles", out var rolesHeader))
            roles = rolesHeader.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(r => r.Trim()).ToList();

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId), // важно: используем "sub"
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Email, $"{userId}@test.com")
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}