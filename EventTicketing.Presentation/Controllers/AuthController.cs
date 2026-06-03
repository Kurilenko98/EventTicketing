// EventTicketing.Presentation/Controllers/AuthController.cs
using EventTicketing.Application.Models.Auth;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace EventTicketing.Presentation.Controllers;

/// <summary>
/// User registration and authentication endpoints.
/// </summary>
[Route("api/[controller]")]
[ApiController]
public class AuthController : ControllerBase
{
    private readonly IMediator _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthController"/> class.
    /// </summary>
    /// <param name="mediator">The MediatR instance.</param>
    public AuthController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Registers a new customer account.
    /// </summary>
    /// <param name="command">The registration details.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 OK with a confirmation message.</returns>
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterCommand command, CancellationToken ct)
    {
        await _mediator.Send(command, ct);
        return Ok(new { message = "User registered successfully" });
    }

    /// <summary>
    /// Authenticates a user and returns a JWT token.
    /// </summary>
    /// <param name="command">The login credentials.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 OK with the JWT token.</returns>
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginCommand command, CancellationToken ct)
    {
        var token = await _mediator.Send(command, ct);
        return Ok(new { token });
    }
}