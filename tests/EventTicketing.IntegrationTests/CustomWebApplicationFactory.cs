using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Events;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Auth;
using EventTicketing.IntegrationTests.Helpers;
using EventTicketing.IntegrationTests.TestServices;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Respawn;
using StackExchange.Redis;
using System.Data.Common;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

[assembly: WebApplicationFactoryContentRoot("EventTicketing.Presentation", "../../../../../EventTicketing.Presentation", "EventTicketing.Presentation.dll", "1")]

namespace EventTicketing.IntegrationTests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:15-alpine")
        .WithDatabase("test_db")
        .WithUsername("test_user")
        .WithPassword("test_pass")
        .WithCleanUp(true)
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine")
        .WithCleanUp(true)
        .Build();

    private Respawner _respawner = null!;
    private DbConnection _dbConnection = null!;

    public FakeTimeProvider TimeProvider { get; } = new FakeTimeProvider(DateTimeOffset.UtcNow);
    public HttpClient HttpClient { get; private set; } = null!;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((context, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            { "Jwt:Key", "Test_Secret_Key_For_Integration_Tests_64bytes_1234567890!@#$%^&*()_+" }
        });
        });
        builder.ConfigureTestServices(services =>
        {
            builder.ConfigureServices(services =>
            {
                // Удаляем все фоновые службы
                var hostedServices = services
                    .Where(d => d.ServiceType == typeof(IHostedService))
                    .ToList();
                foreach (var service in hostedServices)
                {
                    services.Remove(service);
                }
            });
            // Удаляем существующие регистрации DbContext
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            services.AddDbContext<AppDbContext>((sp, options) =>
                options.UseNpgsql(_postgres.GetConnectionString())
                       .EnableSensitiveDataLogging()
                       .LogTo(Console.WriteLine, Microsoft.Extensions.Logging.LogLevel.Information));

            // Подменяем TimeProvider на контролируемый
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(TimeProvider);

            // Подменяем Redis на контейнерный
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = _redis.GetConnectionString();
                options.InstanceName = "EventTicketing_Test_";
            });

            services.RemoveAll<IConnectionMultiplexer>();
            services.AddSingleton<IConnectionMultiplexer>(sp =>
                ConnectionMultiplexer.Connect(_redis.GetConnectionString()));

            // Отключаем JWT и включаем тестовую аутентификацию
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
            })
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });

            services.AddAuthorization();
            // Удаляем все Hosted Services, чтобы Hangfire и DbInitializer не стартовали в тестах
            var hostedServiceDescriptors = services
                .Where(d => d.ServiceType == typeof(IHostedService))
                .ToList();
            foreach (var descriptor in hostedServiceDescriptors)
            {
                services.Remove(descriptor);
            }

            services.AddTransient<INotificationHandler<BookingConfirmedEvent>, TestBookingConfirmedEventHandler>();

            services.AddScoped<OutboxProcessorJob>();

            services.RemoveAll<ICurrentUserService>();
            services.AddScoped<ICurrentUserService>(sp =>
                ActivatorUtilities.CreateInstance<FakeCurrentUserService>(sp));
        });
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await _redis.StartAsync();

        HttpClient = CreateClient();

        // Применяем миграции и сидируем роли ОДИН раз при старте фабрики
        using (var scope = Services.CreateScope())
        {
            var initializer = scope.ServiceProvider.GetRequiredService<IDbInitializer>();

            // Один раз поднимаем схему и базовые данные при старте веб-фабрики
            await initializer.InitializeAsync();
        }

        // Настройка Respawner для быстрой очистки данных между тестами
        _dbConnection = new Npgsql.NpgsqlConnection(_postgres.GetConnectionString());
        await _dbConnection.OpenAsync();

        _respawner = await Respawner.CreateAsync(_dbConnection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = new[] { "public" },
            WithReseed = true,
            TablesToIgnore = new[] { new Respawn.Graph.Table("__EFMigrationsHistory", "public") }
        });
    }

    public async Task ResetDatabaseAsync()
    {
        var respawnOptions = new RespawnerOptions
        {
            TablesToIgnore = ["__EFMigrationsHistory"], // Современный синтаксис
            DbAdapter = DbAdapter.Postgres
        };
        await _respawner.ResetAsync(_dbConnection); // Не забудь передать respawnOptions в ResetAsync, если метод это поддерживает
    }
    public new async Task DisposeAsync()
    {
        if (_dbConnection != null)
            await _dbConnection.DisposeAsync();

        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();

        HttpClient?.Dispose();
    }
}