using EventTicketing.Application;
using EventTicketing.Infrastructure;
using EventTicketing.Infrastructure.Auth;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Presentation.ExceptionHandling;
using Hangfire;
using Hangfire.PostgreSql;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;
using Serilog;
using System.Reflection;

var builder = WebApplication.CreateBuilder(args);

// =========================================================================
// 1. Строгая валидация конфигурации (Fail-Fast паттерн)
// =========================================================================
builder.Services.AddOptions<JwtSettings>()
    .BindConfiguration("Jwt")
    .Validate(settings =>
    {
        if (string.IsNullOrWhiteSpace(settings.Key) || settings.Key.Contains("PLACEHOLDER"))
            return false;
        if (settings.Key.Length < 32)
            return false;
        return true;
    }, "Критическая ошибка: JWT Key отсутствует, содержит placeholder или слишком короткий (минимум 32 символа).")
    .ValidateOnStart();

// =========================================================================
// 2. Системное логирование (Serilog в качестве основного провайдера)
// =========================================================================
builder.Host.UseSerilog((context, config) =>
{
    config.ReadFrom.Configuration(context.Configuration)
          .Enrich.FromLogContext()
          .WriteTo.Console();
});

// =========================================================================
// 3. Регистрация базовых компонентов ядра (Framework Services)
// =========================================================================
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);

// Маршрутизация ошибок через специализированный middleware-компонент
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// =========================================================================
// 4. Сторонние интеграции и планировщики (Hangfire & CORS)
// =========================================================================
builder.Services.AddHangfire(config =>
    config.UsePostgreSqlStorage(options =>
        options.UseNpgsqlConnection(builder.Configuration.GetConnectionString("DefaultConnection"))));
builder.Services.AddHangfireServer();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Default", policy =>
    {
        if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
        {
            policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
        }
        else
        {
            // Промышленная политика — строгий белый список хостов
            var allowedOrigins = builder.Configuration["Cors:AllowedOrigins"]?
                .Split(',', StringSplitOptions.RemoveEmptyEntries);

            if (allowedOrigins is null || allowedOrigins.Length == 0)
                throw new InvalidOperationException("Критическая ошибка безопасности: CORS AllowedOrigins должен быть настроен для Production среды.");

            policy.WithOrigins(allowedOrigins).AllowAnyMethod().AllowAnyHeader();
        }
    });
});

// =========================================================================
// 5. Документирование API (Swagger/OpenAPI)
// =========================================================================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Event Ticketing API", Version = "v1" });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: 'Bearer {token}'",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    c.IncludeXmlComments(xmlPath);
});

// =========================================================================
// ЦЕНТРАЛИЗОВАННАЯ ИНИЦИАЛИЗАЦИЯ МЕДИАТОРА (Composition Root)
// =========================================================================
// Сканирование сборок выполняется строго в точке сборки хоста. Это позволяет
// зарегистрировать Query/Command хэндлеры из обеих сборок, сохраняя чистоту границ.
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblies(
    typeof(EventTicketing.Application.DependencyInjection).Assembly,
    typeof(EventTicketing.Infrastructure.DependencyInjection).Assembly
));
// =========================================================================
// 6. Инициализация слоев Чистой Архитектуры (Clean Architecture Layers)
// =========================================================================
// ВАЖНО: Порядок вызовов критичен! Сначала регистрируется Application, 
// чтобы ValidationBehavior занял первое место в DI-цепочке MediatR Pipeline.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// =========================================================================
// 7. Мониторинг работоспособности (Health Checks)
// =========================================================================
builder.Services.AddHealthChecks()
    .AddNpgSql(
        builder.Configuration.GetConnectionString("DefaultConnection")!,
        "SELECT 1;",
        name: "postgresql",
        tags: new[] { "db", "sql" })
    .AddRedis(
        builder.Configuration.GetConnectionString("Redis")!,
        name: "redis",
        tags: new[] { "cache" });

// =========================================================================
// 8. Воркеры и фоновые демоны (Background Hosted Services)
// =========================================================================
builder.Services.AddHostedService<OutboxBackgroundService>();
builder.Services.AddHostedService<BookingExpiryBackgroundService>();

// Сборка приложения
var app = builder.Build();

// =========================================================================
// HTTP МАРШРУТИЗАЦИЯ И MIDDLEWARE PIPELINE
// =========================================================================

// 1. Окружение разработчика
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// 2. Сквозное логирование HTTP-запросов (Serilog Diagnostic Context)
app.UseSerilogRequestLogging(options =>
{
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("TraceId", httpContext.TraceIdentifier);
        diagnosticContext.Set("UserId", httpContext.User?.FindFirst("sub")?.Value ?? "anonymous");
    };
});

// 3. Безопасность и Глобальная обработка ошибок
app.UseCors("Default");
app.UseExceptionHandler(); // Перехватывает исключения и трансформирует в RFC 7807 Problem Details

// 4. Идентификация и Контроль доступа
app.UseAuthentication();
app.UseAuthorization();

// 5. Конфигурация распределенного планировщика задач (Hangfire Dashboard & Cron Jobs)
if (!app.Environment.IsEnvironment("Testing"))
{
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = new[] { new HangfireAuthorizationFilter() }
    });

    // Регламентные административные задачи (Каждую ночь в 03:00)
    RecurringJob.AddOrUpdate<IdempotentKeyCleanupJob>(
        "cleanup-idempotent-keys",
        job => job.CleanupAsync(CancellationToken.None),
        "0 3 * * *");

    RecurringJob.AddOrUpdate<CleanupOldOutboxMessagesJob>(
        "cleanup-old-outbox-messages",
        job => job.CleanupAsync(CancellationToken.None),
        "0 3 * * *");
}

// 6. Конечные точки (Endpoints Mapping)
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.MapControllers();

// Запуск приложения
app.Run();

/// <summary>
/// Точка входа приложения. Сделана public partial для предоставления доступа 
/// сборке интеграционных тестов (WebApplicationFactory).
/// </summary>
public partial class Program { }