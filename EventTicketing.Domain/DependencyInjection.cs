using EventTicketing.Domain.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicketing.Domain;

/// <summary>
/// Registers domain-layer services into the DI container.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds domain services. Currently only <see cref="IBookingCancellationService"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The modified service collection.</returns>
    public static IServiceCollection AddDomainServices(this IServiceCollection services)
    {
        services.AddTransient<IBookingCancellationService, BookingCancellationService>();
        return services;
    }
}