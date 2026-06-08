using EventTicketing.Application.Common.Exceptions;
using EventTicketing.Application.Models.Auth;
using EventTicketing.Domain.Constants;
using EventTicketing.Infrastructure.Identity;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace EventTicketing.Infrastructure.Auth.Handlers;

public sealed class RegisterCommandHandler : IRequestHandler<RegisterCommand, Unit>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly TimeProvider _timeProvider;

    public RegisterCommandHandler(
        UserManager<ApplicationUser> userManager,
        TimeProvider timeProvider)
    {
        _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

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