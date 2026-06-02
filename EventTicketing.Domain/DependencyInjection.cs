using EventTicketing.Domain.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicketing.Domain;

public static class DependencyInjection
{
    public static IServiceCollection AddDomainServices(this IServiceCollection services)
    {
        services.AddTransient<IBookingCancellationService, BookingCancellationService>();
        return services;
    }
}