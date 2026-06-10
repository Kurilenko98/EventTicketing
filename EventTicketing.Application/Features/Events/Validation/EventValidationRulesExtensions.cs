using EventTicketing.Domain.Constants;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Validation;

/// <summary>
/// Shared validation rules for event-related inputs.
/// </summary>
public static class EventValidationRulesExtensions
{
    /// <summary>
    /// Validates that the title is not empty and does not exceed the maximum length.
    /// </summary>
    public static IRuleBuilderOptions<T, string> ValidTitle<T>(this IRuleBuilder<T, string> ruleBuilder)
        => ruleBuilder.NotEmpty().MaximumLength(EventConstraints.TitleMaxLength);

    /// <summary>
    /// Validates that the description does not exceed the maximum length.
    /// </summary>
    public static IRuleBuilderOptions<T, string> ValidDescription<T>(this IRuleBuilder<T, string> ruleBuilder)
        => ruleBuilder.MaximumLength(EventConstraints.DescriptionMaxLength);

    /// <summary>
    /// Validates that the location is not empty and does not exceed the maximum length.
    /// </summary>
    public static IRuleBuilderOptions<T, string> ValidLocation<T>(this IRuleBuilder<T, string> ruleBuilder)
        => ruleBuilder.NotEmpty().MaximumLength(EventConstraints.LocationMaxLength);

    /// <summary>
    /// Validates that the ticket type name is not empty and does not exceed the maximum length.
    /// </summary>
    public static IRuleBuilderOptions<T, string> ValidTicketName<T>(this IRuleBuilder<T, string> ruleBuilder)
        => ruleBuilder.NotEmpty().MaximumLength(EventConstraints.TicketTypeNameMaxLength);

    /// <summary>
    /// Validates that the ticket price is greater than zero.
    /// </summary>
    public static IRuleBuilderOptions<T, decimal> ValidTicketPrice<T>(this IRuleBuilder<T, decimal> ruleBuilder)
        => ruleBuilder.GreaterThan(0).WithMessage("Price must be greater than zero.");

    /// <summary>
    /// Validates that the ticket quantity is greater than zero.
    /// </summary>
    public static IRuleBuilderOptions<T, int> ValidTicketQuantity<T>(this IRuleBuilder<T, int> ruleBuilder)
        => ruleBuilder.GreaterThan(0).WithMessage("Quantity must be greater than zero.");
}