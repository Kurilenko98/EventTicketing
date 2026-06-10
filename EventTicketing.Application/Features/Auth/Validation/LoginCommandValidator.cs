using EventTicketing.Application.Models.Auth;
using FluentValidation;

namespace EventTicketing.Application.Features.Auth.Validation;

/// <summary>
/// Validates the <see cref="LoginCommand"/> before authentication is attempted.
/// </summary>
public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    /// <summary>
    /// Initializes the validation rules.
    /// </summary>
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}