using FluentValidation;

namespace EventTicketing.Application.Common.Validation;

public static class IdempotencyKeyValidatorExtensions
{
    public static IRuleBuilderOptions<T, string> MustBeValidIdempotencyKey<T>(this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder
            .NotEmpty().WithMessage("Idempotency-Key header is required.")
            .MaximumLength(255).WithMessage("Idempotency-Key must not exceed 255 characters.")
            .Must(key => Guid.TryParse(key, out _)).WithMessage("Idempotency-Key must be a valid GUID.");
    }
}