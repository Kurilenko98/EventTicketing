using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Identity;
using EventTicketing.Infrastructure.Auth;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Behaviors;
using EventTicketing.Infrastructure.Caching;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;
using System.Text;

namespace EventTicketing.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUserService, CurrentUserService>();

            services.AddScoped<DispatchDomainEventsInterceptor>();

            services.AddDbContext<AppDbContext>((serviceProvider, options) =>
                options.UseNpgsql(configuration.GetConnectionString("DefaultConnection"))
                       .AddInterceptors(serviceProvider.GetRequiredService<DispatchDomainEventsInterceptor>()));

            services.AddIdentity<ApplicationUser, IdentityRole<Guid>>()
                .AddEntityFrameworkStores<AppDbContext>()
                .AddDefaultTokenProviders();

            var jwtSettings = configuration.GetSection("Jwt");
            var key = Encoding.UTF8.GetBytes(jwtSettings["Key"]);

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
                .AddJwtBearer(options =>
                {
                    options.RequireHttpsMetadata = false;
                    options.SaveToken = true;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(key),
                        ValidateIssuer = true,
                        ValidIssuer = jwtSettings["Issuer"],
                        ValidateAudience = true,
                        ValidAudience = jwtSettings["Audience"],
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.Zero
                    };
                });

            services.Configure<JwtSettings>(configuration.GetSection("Jwt"));

            services.AddScoped<IDbInitializer, DbInitializerService>();
            services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
            services.AddHostedService<DbInitializer>();
            services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());
            services.AddTransient<BookingExpiryJob>();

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

            // Внешний слой: повтор при конфликтах конкурентности
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ScopedRetryBehavior<,>));

            // Идемпотентность с транзакцией (если ещё нет)
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(IdempotentCommandBehavior<,>));

            // Транзакция, если ещё не открыта
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));

            return services;
        }
    }
}