using EventTicketing.Application;
using EventTicketing.Infrastructure;
using EventTicketing.Infrastructure.Auth;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Presentation.ExceptionHandling;
using EventTicketing.Presentation.Filters;
using Hangfire;
using Hangfire.PostgreSql;
using HealthChecks.Redis;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// ===== Строгая валидация конфигурации (Fail Fast) =====
builder.Services.AddOptions<JwtOptions>()
    .BindConfiguration(JwtOptions.SectionName)
    .Validate(options =>
    {
        if (string.IsNullOrWhiteSpace(options.Key) || options.Key.Contains("PLACEHOLDER"))
            return false;

        // Дополнительная секьюрити-проверка длины ключа (HS256 требует минимум 256 бит / 32 символа)
        if (options.Key.Length < 32)
            return false;

        return true;
    }, "CRITICAL ERROR: JWT Key is missing, uses placeholder, or is too short. App startup aborted.")
    .ValidateOnStart(); // <-- Именно это заставит проверку ждать финализации конфигурации фабрикой

// ... остальной код builder.Services
builder.Host.UseSerilog((context, config) =>
{
    config.ReadFrom.Configuration(context.Configuration)
          .Enrich.FromLogContext()
          .WriteTo.Console();
});

// ===== Services =====
builder.Services.AddControllers(opt =>
{
    opt.Filters.Add<IdempotencyHeaderFilter>();
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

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
            // Production – жёсткая проверка
            var allowedOrigins = builder.Configuration["Cors:AllowedOrigins"]?
                .Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (allowedOrigins is null || allowedOrigins.Length == 0)
                throw new InvalidOperationException("CORS AllowedOrigins must be configured in Production environment.");
            policy.WithOrigins(allowedOrigins).AllowAnyMethod().AllowAnyHeader();
        }
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "Event Ticketing API", Version = "v1" });

    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer' [space] and then your token",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication();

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

builder.Services.AddHostedService<OutboxBackgroundService>();
builder.Services.AddHostedService<BookingExpiryBackgroundService>();

var app = builder.Build();

// ===== HTTP Pipeline =====
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging(options =>
{
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("TraceId", httpContext.TraceIdentifier);
        diagnosticContext.Set("UserId", httpContext.User?.FindFirst("sub")?.Value ?? "anonymous");
    };
});

app.UseCors("Default");
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

if (!app.Environment.IsEnvironment("Testing"))
{
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = new[] { new HangfireAuthorizationFilter() }
    });

    // Административные задачи, выполняемые раз в сутки ночью
    RecurringJob.AddOrUpdate<IdempotentKeyCleanupJob>(
        "cleanup-idempotent-keys",
        job => job.CleanupAsync(CancellationToken.None),
        "0 3 * * *");

    RecurringJob.AddOrUpdate<CleanupOldOutboxMessagesJob>(
        "cleanup-old-outbox-messages",
        job => job.CleanupAsync(CancellationToken.None),
        "0 3 * * *");
}


app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.MapControllers();

app.Run();

public partial class Program { }