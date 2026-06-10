using FluentValidation;

namespace EventTicketing.Application.Common.Validation;

/// <summary>
/// Extension methods for validating idempotency keys in FluentValidation rules.
/// </summary>
public static class IdempotencyKeyValidatorExtensions
{
    /// <summary>
    /// Adds validation rules that ensure the property value is a non-empty GUID
    /// not exceeding 255 characters. Used for the Idempotency-Key header.
    /// </summary>
    public static IRuleBuilderOptions<T, string> MustBeValidIdempotencyKey<T>(this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder
            .NotEmpty().WithMessage("Idempotency-Key header is required.")
            .MaximumLength(255).WithMessage("Idempotency-Key must not exceed 255 characters.")
            .Must(key => Guid.TryParse(key, out _)).WithMessage("Idempotency-Key must be a valid GUID.");
    }
}