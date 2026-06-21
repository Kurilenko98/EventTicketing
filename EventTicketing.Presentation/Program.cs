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

var builder = WebApplication.CreateBuilder(args);

// =========================================================================
// 1. Strict configuration validation (Fail-Fast pattern)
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
    }, "Critical error: JWT Key is missing, contains a placeholder, or is too short (minimum 32 characters).")
    .ValidateOnStart();

// =========================================================================
// 2. System logging (Serilog as the primary provider)
// =========================================================================
builder.Host.UseSerilog((context, config) =>
{
    config.ReadFrom.Configuration(context.Configuration)
          .Enrich.FromLogContext()
          .WriteTo.Console();
});

// =========================================================================
// 3. Core framework services registration
// =========================================================================
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);

// Centralized exception handling middleware
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// =========================================================================
// 4. Third-party integrations and schedulers (Hangfire & CORS)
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
            // Production policy – strict whitelist of allowed origins
            var allowedOrigins = builder.Configuration["Cors:AllowedOrigins"]?
                .Split(',', StringSplitOptions.RemoveEmptyEntries);

            if (allowedOrigins is null || allowedOrigins.Length == 0)
                throw new InvalidOperationException(
                    "Critical security error: CORS AllowedOrigins must be configured for the Production environment.");

            policy.WithOrigins(allowedOrigins).AllowAnyMethod().AllowAnyHeader();
        }
    });
});

// =========================================================================
// 5. API documentation (Swagger/OpenAPI)
// =========================================================================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Event Ticketing API",
        Version = "v1",
        Description = "Промышленный API для системы бронирования билетов и управления событиями."
    });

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

    var baseDirectory = AppContext.BaseDirectory;

    var xmlFiles = Directory.GetFiles(baseDirectory, "EventTicketing.*.xml");

    foreach (var xmlFile in xmlFiles)
    {
        if (File.Exists(xmlFile))
        {
            c.IncludeXmlComments(xmlFile);
        }
    }
});

// =========================================================================
// CENTRALIZED MEDIATR INITIALIZATION (Composition Root)
// =========================================================================
// Assembly scanning is performed strictly at the host build point. This
// registers Query/Command handlers from both assemblies while preserving
// clean layer boundaries.
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblies(
    typeof(EventTicketing.Application.DependencyInjection).Assembly,
    typeof(EventTicketing.Infrastructure.DependencyInjection).Assembly
));

// =========================================================================
// 6. Clean Architecture layer initialization
// =========================================================================
// IMPORTANT: Call order is critical! Application is registered first so that
// ValidationBehavior occupies the first position in the MediatR DI pipeline chain.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// =========================================================================
// 7. Health checks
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
// 8. Background workers and hosted services
// =========================================================================
builder.Services.AddHostedService<OutboxBackgroundService>();
builder.Services.AddHostedService<BookingExpiryBackgroundService>();

var app = builder.Build();

// =========================================================================
// HTTP ROUTING AND MIDDLEWARE PIPELINE
// =========================================================================

// 1. Developer environment
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// 2. HTTP request logging (Serilog Diagnostic Context)
app.UseSerilogRequestLogging(options =>
{
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("TraceId", httpContext.TraceIdentifier);
        diagnosticContext.Set("UserId", httpContext.User?.FindFirst("sub")?.Value ?? "anonymous");
    };
});

// 3. Security and global error handling
app.UseCors("Default");
app.UseExceptionHandler();

// 4. Authentication and authorization
app.UseAuthentication();
app.UseAuthorization();

// 5. Distributed scheduler configuration (Hangfire Dashboard & Cron Jobs)
if (!app.Environment.IsEnvironment("Testing"))
{
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = new[] { new HangfireAuthorizationFilter() }
    });

    // Scheduled administrative tasks (every night at 03:00)
    RecurringJob.AddOrUpdate<IdempotentKeyCleanupJob>(
        "cleanup-idempotent-keys",
        job => job.CleanupAsync(CancellationToken.None),
        "0 3 * * *");

    RecurringJob.AddOrUpdate<CleanupOldOutboxMessagesJob>(
        "cleanup-old-outbox-messages",
        job => job.CleanupAsync(CancellationToken.None),
        "0 3 * * *");
}

// 6. Endpoint mapping
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.MapControllers();

app.Run();

/// <summary>
/// Application entry point. Declared as public partial to provide access
/// for the integration test assembly using WebApplicationFactory.
/// </summary>
public partial class Program { }