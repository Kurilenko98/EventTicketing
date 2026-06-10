using EventTicketing.Application.Models.Auth;
using FluentValidation;

namespace EventTicketing.Application.Features.Auth.Validation;

/// <summary>
/// Validates the <see cref="RegisterCommand"/> before account creation.
/// </summary>
public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    /// <summary>
    /// Initializes the validation rules.
    /// </summary>
    public RegisterCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
        RuleFor(x => x.FullName).NotEmpty();
    }
}