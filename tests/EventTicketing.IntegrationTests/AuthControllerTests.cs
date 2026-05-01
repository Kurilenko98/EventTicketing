using EventTicketing.Application.Models.Auth;
using FluentAssertions;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class AuthControllerTests : IntegrationTestBase
{

    public AuthControllerTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task Register_ShouldReturnOk_WithValidModel()
    {
        var command = new RegisterCommand($"newuser_{Guid.NewGuid()}@test.com", "SecurePass123!", "New User");
        var response = await Client.PostAsJsonAsync("/api/auth/register", command);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_ShouldReturnBadRequest_WithInvalidEmail()
    {
        var command = new RegisterCommand("not-an-email", "SecurePass123!", "User");
        var response = await Client.PostAsJsonAsync("/api/auth/register", command);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_ShouldReturnToken_WithValidCredentials()
    {
        var email = $"loginuser_{Guid.NewGuid()}@test.com";
        var password = "Login123!";
        var regResponse = await Client.PostAsJsonAsync("/api/auth/register",
            new RegisterCommand(email, password, "Login User"));
        regResponse.EnsureSuccessStatusCode();

        var loginCommand = new LoginCommand(email, password);
        var response = await Client.PostAsJsonAsync("/api/auth/login", loginCommand);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadFromJsonAsync<LoginResponse>();
        content!.Token.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Login_ShouldReturnUnauthorized_WithWrongPassword()
    {
        var email = $"wrong_{Guid.NewGuid()}@test.com";
        await Client.PostAsJsonAsync("/api/auth/register",
            new RegisterCommand(email, "Pass1234!", "User"));

        var response = await Client.PostAsJsonAsync("/api/auth/login",
            new LoginCommand(email, "WrongPass1!"));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private record LoginResponse(string Token);
}