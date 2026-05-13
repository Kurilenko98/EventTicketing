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
            .AddJwtBearer(); // Без параметров – настройки подхватятся из ConfigureJwtBearerOptions

            services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();

            services.Configure<JwtSettings>(configuration.GetSection("Jwt"));

            services.AddScoped<IDbInitializer, DbInitializerService>();
            services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
            services.AddHostedService<DbInitializer>();
            services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());
            //services.AddTransient<BookingExpiryJob>();
            services.AddScoped<IBookingExpiryService, BookingExpiryService>();
            // Redis
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = configuration.GetConnectionString("Redis");
                options.InstanceName = "EventTicketing_";
            });

            services.AddSingleton<IConnectionMultiplexer>(sp =>
            {
                var configStr = configuration.GetConnectionString("Redis")!;
                var config = ConfigurationOptions.Parse(configStr);
                config.AbortOnConnectFail = false;   // разрешаем стартовать без Redis
                config.ConnectRetry = 5;            // повторные попытки подключения
                return ConnectionMultiplexer.Connect(config);
            });
            services.AddScoped<ICacheService, RedisCacheService>();
            services.AddScoped<IChangeTrackerCleaner, ChangeTrackerCleaner>();

            services.AddScoped<IIdempotencyService, IdempotencyService>();


            services.AddTransient<ICacheTagProvider<GetEventByIdQuery>, GetEventByIdCacheTagProvider>();

            services.AddTransient<IdempotentKeyCleanupJob>();
            services.AddTransient<CleanupOldOutboxMessagesJob>();

            services.AddSingleton<IDistributedLock, RedisLockService>();

            services.AddTransient<ICacheTagProvider<GetEventsQuery>, GetEventsCacheTagProvider>();

            services.AddScoped<IEventSearchProvider, PostgreSqlEventSearchProvider>();
            services.AddScoped<InboxAwarePublisher>();

            services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly()));

            // Behaviors – строгий порядок от внешнего к внутреннему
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