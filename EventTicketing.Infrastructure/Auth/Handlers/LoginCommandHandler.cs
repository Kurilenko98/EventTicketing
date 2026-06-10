using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Models.Auth;
using EventTicketing.Infrastructure.Identity;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace EventTicketing.Infrastructure.Auth.Handlers;

/// <summary>
/// Handles user login by validating credentials and returning a JWT.
/// </summary>
public class LoginCommandHandler : IRequestHandler<LoginCommand, string>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;

    /// <summary>
    /// Initializes a new instance with identity and JWT dependencies.
    /// </summary>
    public LoginCommandHandler(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IJwtTokenGenerator jwtTokenGenerator)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _jwtTokenGenerator = jwtTokenGenerator;
    }

    /// <inheritdoc/>
    public async Task<string> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null)
            throw new UnauthorizedAccessException("Invalid credentials.");

        var result = await _signInManager.CheckPasswordSignInAsync(user, request.Password, false);
        if (!result.Succeeded)
            throw new UnauthorizedAccessException("Invalid credentials.");

        var roles = await _userManager.GetRolesAsync(user);
        return _jwtTokenGenerator.GenerateToken(user, roles);
    }
}