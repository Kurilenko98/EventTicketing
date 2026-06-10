using MediatR;

namespace EventTicketing.Application.Models.Auth;

/// <summary>
/// Command to authenticate a user and receive a JWT.
/// </summary>
public record LoginCommand(string Email, string Password) : IRequest<string>;