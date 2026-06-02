using EventTicketing.Application.Common.Behaviors;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace EventTicketing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Автоматическая регистрация всех валидаторов FluentValidation из текущей сборки (Application)
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        // Первое и главное звено конвейера MediatR — сквозная валидация входных запросов
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        return services;
    }
}