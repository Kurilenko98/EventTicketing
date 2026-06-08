using EventTicketing.Application.Common.Behaviors;
using MediatR;

namespace EventTicketing.Application.Models.Auth;

public record RegisterCommand(string Email, string Password, string FullName) : IRequest<Unit>, ITransactionalCommand;