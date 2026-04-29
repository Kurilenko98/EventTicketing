using MediatR;

namespace EventTicketing.Application.Models.Auth;

public record LoginCommand(string Email, string Password) : IRequest<string>;  // возвращает JWT