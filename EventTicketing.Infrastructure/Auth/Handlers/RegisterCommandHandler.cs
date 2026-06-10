using EventTicketing.Application.Common.Exceptions;
using EventTicketing.Application.Models.Auth;
using EventTicketing.Domain.Constants;
using EventTicketing.Infrastructure.Identity;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace EventTicketing.Infrastructure.Auth.Handlers;

/// <summary>
/// Handles new user registration. Creates the user in the identity store and
/// assigns the <see cref="Roles.Customer"/> role.
/// </summary>
public sealed class RegisterCommandHandler : IRequestHandler<RegisterCommand, Unit>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance with the user manager and time provider.
    /// </summary>
    public RegisterCommandHandler(
        UserManager<ApplicationUser> userManager,
        TimeProvider timeProvider)
    {
        _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <inheritdoc/>
    public async Task<Unit> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        ApplicationUser user = new()
        {
            UserName = request.Email,
            Email = request.Email,
            FullName = request.FullName,
            CreatedAt = _timeProvider.GetUtcNow()
        };

        IdentityResult createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            throw MapIdentityErrorsToException(createResult.Errors);
        }

        IdentityResult roleResult = await _userManager.AddToRoleAsync(user, Roles.Customer);
        if (!roleResult.Succeeded)
        {
            throw MapIdentityErrorsToException(roleResult.Errors);
        }

        return Unit.Value;
    }

    /// <summary>
    /// Converts a collection of <see cref="IdentityError"/> into an
    /// <see cref="IdentityOperationException"/> grouped by error code.
    /// </summary>
    private static IdentityOperationException MapIdentityErrorsToException(IEnumerable<IdentityError> errors)
    {
        var mappedErrors = errors
            .GroupBy(e => e.Code)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e => e.Description).ToArray());

        return new IdentityOperationException(mappedErrors);
    }
}