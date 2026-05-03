using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Auth;
using EventTicketing.Presentation;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:15-alpine")
        .WithDatabase("test_db")
        .WithUsername("test_user")
        .WithPassword("test_pass")
        .WithCleanUp(true)
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder()
        .WithImage("redis:7-alpine")
        .WithCleanUp(true)
        .Build();

    private Respawner _respawner = null!;
    private DbConnection _dbConnection = null!;

    public FakeTimeProvider TimeProvider { get; } = new FakeTimeProvider(DateTimeOffset.UtcNow);

    public HttpClient HttpClient { get; private set; } = null!;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            // Удаляем существующие регистрации DbContext
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            // Регистрируем интерцептор, если ещё не зарегистрирован (на случай, если он не добавлен в тестовый DI)
            services.TryAddScoped<DispatchDomainEventsInterceptor>();

            services.AddDbContext<AppDbContext>((sp, options) =>
                options.UseNpgsql(_postgres.GetConnectionString())
                       .EnableSensitiveDataLogging()
                       .LogTo(Console.WriteLine, Microsoft.Extensions.Logging.LogLevel.Information)
                       .AddInterceptors(sp.GetRequiredService<DispatchDomainEventsInterceptor>()));

            // Подменяем TimeProvider на контролируемый
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(TimeProvider);

            // Подменяем Redis на контейнерный
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = _redis.GetConnectionString();
                options.InstanceName = "EventTicketing_Test_";
            });

            // Удаляем существующую регистрацию IConnectionMultiplexer и добавляем новую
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

            services.AddTransient<OutboxProcessorJob>();
            //services.AddTransient(typeof(INotificationHandler<>), typeof(Helpers.NullDomainEventHandler<>));
        });
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await _redis.StartAsync();

        HttpClient = CreateClient();

        // Инициализация Respawner
        _dbConnection = new Npgsql.NpgsqlConnection(_postgres.GetConnectionString());
        await _dbConnection.OpenAsync();
        _respawner = await Respawner.CreateAsync(_dbConnection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = new[] { "public" },
            WithReseed = true // сброс автоинкремента
        });
    }

    public async Task ResetDatabaseAsync()
    {
        await _respawner.ResetAsync(_dbConnection);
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