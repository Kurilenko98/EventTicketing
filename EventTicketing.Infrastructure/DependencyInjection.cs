using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Application.Common.Options;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Infrastructure.Auth;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Behaviors;
using EventTicketing.Infrastructure.Caching;
using EventTicketing.Infrastructure.Configurations;
using EventTicketing.Infrastructure.Identity;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Repositories;
using EventTicketing.Infrastructure.Search;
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
using System.Text;

namespace EventTicketing.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUserService, CurrentUserService>();


            services.AddDbContext<AppDbContext>((serviceProvider, options) =>
                options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

            services.AddIdentity<ApplicationUser, IdentityRole<Guid>>()
                .AddEntityFrameworkStores<AppDbContext>()
                .AddDefaultTokenProviders();

            var jwtSettings = configuration.GetSection("Jwt");
            var jwtKey = configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT Key is not configured in appsettings or environment.");
            var key = Encoding.UTF8.GetBytes(jwtKey);

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(); 

            services.AddAuthorization();

            services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();

            services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));

            services.AddScoped<IDbInitializer, DbInitializerService>();
            services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
            services.AddHostedService<DbInitializer>();
            services.AddScoped<IBookingExpiryService, BookingExpiryService>();
            services.Configure<BookingOptions>(configuration.GetSection(BookingOptions.SectionName));
            services.Configure<RedisOptions>(options =>
            {
                var instanceName = configuration["Redis:InstanceName"] ?? "EventTicketing_";
                options.InstanceName = instanceName;
            });

            services.AddSingleton<IConnectionMultiplexer>(sp =>
            {
                var configStr = configuration.GetConnectionString("Redis")!;
                var config = ConfigurationOptions.Parse(configStr);
                config.AbortOnConnectFail = false;
                config.ConnectRetry = 5;
                return ConnectionMultiplexer.Connect(config);
            });

            services.AddScoped<ICacheService, RedisCacheService>();
            services.AddScoped<IChangeTrackerCleaner, ChangeTrackerCleaner>();
            // Репозитории
            services.AddScoped<IBookingRepository, BookingRepository>();
            services.AddScoped<IEventRepository, EventRepository>();
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IReadDbContext, ReadDbContext>();

            services.AddScoped<IIdempotencyService, IdempotencyService>();


            services.AddTransient<ICacheTagProvider<GetEventByIdQuery>, GetEventByIdCacheTagProvider>();

            services.AddTransient<IdempotentKeyCleanupJob>();
            services.AddTransient<CleanupOldOutboxMessagesJob>();

            services.AddSingleton<IDistributedLock, RedisLockService>();

            services.AddScoped<IEventSearchProvider, PostgreSqlEventSearchProvider>();
            services.TryDecorate(typeof(INotificationHandler<>), typeof(InboxIdempotencyDecorator<>));
            services.AddScoped<OutboxProcessorJob>();

            services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssemblies(
        Assembly.GetExecutingAssembly(),
        typeof(Application.DependencyInjection).Assembly));

            // Thread-safe: RandomNumberGenerator.GetBytes is safe for concurrent use.
            services.AddSingleton<ITicketNumberGenerator, TicketNumberGenerator>();
            services.Configure<ConcurrencyRetryOptions>(configuration.GetSection(ConcurrencyRetryOptions.Position));

            // Удалить:
            // services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ScopedRetryBehavior<,>));
            // services.AddTransient(typeof(IPipelineBehavior<,>), typeof(IdempotentCommandBehavior<,>));
            // services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));   // для идемпотентных команд

            // Оставить/добавить:
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(IdempotentTransactionBehavior<,>)); // IIdempotentCommand<T>
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));           // ITransactionalCommand (не idempotent)
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(QueryCachingBehavior<,>));

            // Если есть не‑идемпотентные команды с IConcurrentCommand, можно добавить ScopedRetryBehavior отдельно,
            // но в текущем проекте таких нет.

            // ===== CRITICAL: registration order matters for concurrency retry =====
            // ScopedRetryBehavior must be registered BEFORE TransactionBehavior
            // so that each retry attempt gets a fresh transaction instead of
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ScopedRetryBehavior<,>));
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(QueryCachingBehavior<,>));
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(IdempotentCommandBehavior<,>));

            return services;
        }
    }
}