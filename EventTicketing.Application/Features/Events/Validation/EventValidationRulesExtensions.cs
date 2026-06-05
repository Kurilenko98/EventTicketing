using EventTicketing.Domain.Constants;
using FluentValidation;

namespace EventTicketing.Application.Features.Events.Validation;

public static class EventValidationRulesExtensions
{
    // Правила для сущности Event
    public static IRuleBuilderOptions<T, string> ValidTitle<T>(this IRuleBuilder<T, string> ruleBuilder)
        => ruleBuilder.NotEmpty().MaximumLength(EventConstraints.TitleMaxLength);

    public static IRuleBuilderOptions<T, string> ValidDescription<T>(this IRuleBuilder<T, string> ruleBuilder)
        => ruleBuilder.MaximumLength(EventConstraints.DescriptionMaxLength);

    public static IRuleBuilderOptions<T, string> ValidLocation<T>(this IRuleBuilder<T, string> ruleBuilder)
        => ruleBuilder.NotEmpty().MaximumLength(EventConstraints.LocationMaxLength);

    // Правила для входных данных TicketType (DTO/Commands)
    public static IRuleBuilderOptions<T, string> ValidTicketName<T>(this IRuleBuilder<T, string> ruleBuilder)
        => ruleBuilder.NotEmpty().MaximumLength(EventConstraints.TicketTypeNameMaxLength);

    public static IRuleBuilderOptions<T, decimal> ValidTicketPrice<T>(this IRuleBuilder<T, decimal> ruleBuilder)
        => ruleBuilder.GreaterThan(0).WithMessage("Price must be greater than zero.");

    public static IRuleBuilderOptions<T, int> ValidTicketQuantity<T>(this IRuleBuilder<T, int> ruleBuilder)
        => ruleBuilder.GreaterThan(0).WithMessage("Quantity must be greater than zero.");
}