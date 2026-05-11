using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Application.Common.Behaviors;

public class AuthorizationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IUserRequest
{
    private readonly ICurrentUserService _currentUserService;
    private readonly ILogger<AuthorizationBehavior<TRequest, TResponse>> _logger;

    public AuthorizationBehavior(
        ICurrentUserService currentUserService,
        ILogger<AuthorizationBehavior<TRequest, TResponse>> logger)
    {
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var currentUserId = _currentUserService.GetRequiredUserId();

        if (request.UserId != currentUserId && !_currentUserService.IsInRole(Roles.Admin))
        {
            _logger.LogWarning("Authorization failed: User {CurrentUserId} tried to act as {RequestedUserId}",
                currentUserId, request.UserId);
            throw new UnauthorizedDomainException("Access denied: identity mismatch.");
        }

        return await next();
    }
}