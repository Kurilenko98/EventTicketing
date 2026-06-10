using MediatR;

namespace EventTicketing.Application.Models.Auth;

/// <summary>
/// Command to register a new customer account.
/// </summary>
public record RegisterCommand(string Email, string Password, string FullName) : IRequest<Unit>;