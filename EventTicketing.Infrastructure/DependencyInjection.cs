using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Infrastructure.Auth;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Behaviors;
using EventTicketing.Infrastructure.Caching;
using EventTicketing.Infrastructure.Identity;
using EventTicketing.Infrastructure.Outbox;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Search;
using EventTicketing.Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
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

            services.Configure<JwtSettings>(configuration.GetSection("Jwt"));

            services.AddScoped<IDbInitializer, DbInitializerService>();
            services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
            services.AddHostedService<DbInitializer>();
            services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());
            services.AddScoped<IBookingExpiryService, BookingExpiryService>();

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

            services.AddScoped<IIdempotencyService, IdempotencyService>();


            services.AddTransient<ICacheTagProvider<GetEventByIdQuery>, GetEventByIdCacheTagProvider>();

            services.AddTransient<IdempotentKeyCleanupJob>();
            services.AddTransient<CleanupOldOutboxMessagesJob>();

            services.AddSingleton<IDistributedLock, RedisLockService>();

            services.AddScoped<IEventSearchProvider, PostgreSqlEventSearchProvider>();
            services.AddScoped<InboxAwarePublisher>();
            services.AddScoped<OutboxProcessorJob>();

            services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly()));

            // Behaviors – строгий порядок от внешнего к внутреннему
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ScopedRetryBehavior<,>));
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));        // 1. Валидация
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(IdempotentCommandBehavior<,>));  // 2. Идемпотентность
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(QueryCachingBehavior<,>));
            //services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));        // 3. Транзакция

            // Behaviors – порядок от внешнего к внутреннему:
            // 1. Retry (самый внешний)
            // 2. Авторизация
            // 3. Валидация
            // 4. Кэширование запросов (только для IRequest, ICachedQuery)
            // 5. Транзакция
            // 6. Идемпотентность (внутри транзакции, атомарно с бизнес-логикой)

            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ScopedRetryBehavior<,>));
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(QueryCachingBehavior<,>));
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(IdempotentCommandBehavior<,>));

            return services;
        }
    }
}