using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Application.Common.Options;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Domain;
using EventTicketing.Infrastructure.Auth;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Behaviors;
using EventTicketing.Infrastructure.Caching;
using EventTicketing.Infrastructure.Configurations;
using EventTicketing.Infrastructure.Identity;
using EventTicketing.Infrastructure.Options;
using EventTicketing.Infrastructure.Outbox;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Repositories;
using EventTicketing.Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System.Reflection;

namespace EventTicketing.Infrastructure;

/// <summary>
/// Registers all infrastructure-layer services into the DI container.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Configures infrastructure services including database, identity, caching,
    /// authentication, repositories, unit of work, background jobs, and MediatR
    /// pipeline behaviors.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The modified service collection.</returns>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // 1. System context management services
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddSingleton(new InfrastructureJsonOptions());
        services.AddMemoryCache();
        services.AddOptions<BackgroundServicesOptions>().Bind(configuration.GetSection(BackgroundServicesOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();

        // 2. Data persistence (PostgreSQL & Identity)
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped<IDbInitializer, DbInitializerService>();
        services.AddHostedService<DbInitializer>();

        // 3. Security and cryptography (JWT)
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer();

        services.AddAuthorization();
        services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

        // 4. Strongly-typed options
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.Configure<BookingOptions>(configuration.GetSection(BookingOptions.SectionName));
        services.Configure<ConcurrencyRetryOptions>(configuration.GetSection(ConcurrencyRetryOptions.Position));
        services.Configure<RedisOptions>(options =>
        {
            options.InstanceName = configuration["Redis:InstanceName"] ?? "EventTicketing_";
        });
        services.AddOptions<SearchOptions>()
            .Bind(configuration.GetSection(SearchOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // 5. Distributed caching and locking (Redis)
        services.AddSingleton<IConnectionMultiplexer>(sp =>
        {
            var redisOptions = sp.GetRequiredService<IOptions<RedisOptions>>().Value;
            var configStr = configuration.GetConnectionString("Redis")
                ?? throw new InvalidOperationException("Redis connection string is missing.");

            var config = ConfigurationOptions.Parse(configStr);
            config.AbortOnConnectFail = false;
            config.ConnectRetry = 5;
            return ConnectionMultiplexer.Connect(config);
        });
        services.AddSingleton<KeyedLock<string>>();

        services.AddScoped<ICacheService, RedisCacheService>();
        services.AddSingleton<IDistributedLock, RedisLockService>();

        // 6. Data access (Repositories & Unit of Work)
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IDatabaseExceptionAnalyzer, PostgresDatabaseExceptionAnalyzer>();

        // 7. Domain services
        services.AddSingleton<ITicketNumberGenerator, TicketNumberGenerator>();
        services.AddDomainServices();

        // 8. Message processing and background jobs (Outbox / Inbox)
        services.AddSingleton<IBookingExpiryService, BookingExpiryService>();
        services.AddTransient<IdempotentKeyCleanupJob>();
        services.AddTransient<CleanupOldOutboxMessagesJob>();
        services.AddScoped<OutboxProcessorJob>();

        var infrastructureAssembly = Assembly.GetExecutingAssembly();
        var migratorTypes = infrastructureAssembly.GetTypes()
            .Where(t => typeof(IEventMigrator).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface);

        foreach (var migratorType in migratorTypes)
        {
            services.AddSingleton(typeof(IEventMigrator), migratorType);
        }

        services.AddSingleton<IEventTypeRegistry>(sp =>
        {
            var jsonOptions = sp.GetRequiredService<InfrastructureJsonOptions>().SerializerOptions;
            var migrators = sp.GetServices<IEventMigrator>();
            return new EventTypeRegistry(jsonOptions, migrators);
        });

        // Inbound message deduplication (Inbox Pattern)
        services.TryDecorate(typeof(INotificationHandler<>), typeof(InboxIdempotencyDecorator<>));

        // 9. MediatR pipeline: caching first, then idempotency and transactions
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(QueryCachingBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(IdempotentTransactionBehavior<,>));

        // Cache tag providers
        services.AddTransient<ICacheTagProvider<GetEventByIdQuery>, GetEventByIdCacheTagProvider>();

        return services;
    }
}