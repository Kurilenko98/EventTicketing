using EventTicketing.Infrastructure.Auth;
using EventTicketing.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using System.IdentityModel.Tokens.Jwt;
using Xunit;

namespace EventTicketing.Infrastructure.UnitTests.Auth;

public class JwtTokenGeneratorTests
{
    [Fact]
    public void GenerateToken_ShouldUseFakeTimeProvider_ForExpiry()
    {
        // Arrange
        var timeProvider = new FakeTimeProvider();
        var jwtSettings = Microsoft.Extensions.Options.Options.Create(new JwtSettings
        {
            Key = "Test_Secret_Key_For_Integration_Tests_64bytes_1234567890!@#$%^&*()_+",
            Issuer = "TestIssuer",
            Audience = "TestAudience",
            ExpireMinutes = 60
        });
        var generator = new JwtTokenGenerator(jwtSettings, timeProvider);

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = "test@example.com",
            UserName = "test@example.com"
        };

        // Act
        var token = generator.GenerateToken(user, new List<string>());

        // Assert
        var handler = new JwtSecurityTokenHandler();
        var jwt = handler.ReadJwtToken(token);
        jwt.ValidTo.Should().Be(timeProvider.GetUtcNow().AddMinutes(60).UtcDateTime);
    }
}