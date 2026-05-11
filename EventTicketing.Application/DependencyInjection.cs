using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Events.Queries;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace EventTicketing.Application
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplication(this IServiceCollection services)
        {
            services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly()));
            services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(Common.Behaviors.ValidationBehavior<,>));
            // ConcurrencyRetryBehavior теперь регистрируется в Infrastructure

            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(QueryCachingBehavior<,>));

            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));

            return services;
        }
    }
}