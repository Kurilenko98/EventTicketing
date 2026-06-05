using EventTicketing.Application.Models.Auth;
using FluentValidation;

namespace EventTicketing.Application.Features.Auth.Validation;

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}