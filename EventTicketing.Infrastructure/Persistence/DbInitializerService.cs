using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Constants;
using EventTicketing.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;

namespace EventTicketing.Infrastructure.Persistence;

public class DbInitializerService : IDbInitializer
{
    // Уникальный фиксированный ID блокировки миграций для данного приложения.
    // Больше не зависит от строк подключения и гарантирует консистентность распределенного лока.
    private const int MigrationAdvisoryLockId = 19840609;

    private readonly AppDbContext _dbContext;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DbInitializerService> _logger;
    private readonly IConfiguration _configuration;

    public DbInitializerService(
        AppDbContext dbContext,
        RoleManager<IdentityRole<Guid>> roleManager,
        UserManager<ApplicationUser> userManager,
        TimeProvider timeProvider,
        ILogger<DbInitializerService> logger,
        IConfiguration configuration)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _roleManager = roleManager ?? throw new ArgumentNullException(nameof(roleManager));
        _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        _ = await _dbContext.Database.ExecuteSqlRawAsync("CREATE SCHEMA IF NOT EXISTS public;", cancellationToken);

        var connection = (NpgsqlConnection)_dbContext.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        // Блокирующий вызов. Поток засыпает на уровне БД, если другой под уже выполняет миграцию.
        await using (var lockCmd = new NpgsqlCommand($"SELECT pg_advisory_lock({MigrationAdvisoryLockId})", connection))
        {
            _logger.LogInformation("Acquiring database migration advisory lock ({LockId})...", MigrationAdvisoryLockId);
            await lockCmd.ExecuteScalarAsync(cancellationToken);
            _logger.LogInformation("Database migration advisory lock acquired.");
        }

        try
        {
            // Выполняем миграции. На этом этапе мы гарантированно единственные монопольные владельцы контекста схемы.
            await _dbContext.Database.MigrateAsync(cancellationToken);
            _logger.LogInformation("Pending migrations applied successfully.");

            await SeedRolesAsync();
            await SeedAdminUserAsync();
            _logger.LogInformation("Database initialized and seeded successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Database initialization failed critically during migration or seeding.");
            throw;
        }
        finally
        {
            // Защита от Exception Masking: выполняем разблокировку только если соединение «живо»
            if (connection.State == ConnectionState.Open)
            {
                try
                {
                    // Используем CancellationToken.None, чтобы гарантировать выполнение команды при отмене родительского потока
                    await using var unlockCmd = new NpgsqlCommand($"SELECT pg_advisory_unlock({MigrationAdvisoryLockId})", connection);
                    _ = await unlockCmd.ExecuteNonQueryAsync(CancellationToken.None);
                    _logger.LogInformation("Database migration advisory lock released successfully.");
                }
                catch (Exception unlockEx)
                {
                    // Логируем ошибку разблокировки, но не пробрасываем её вверх, чтобы не затереть оригинальное исключение из блока try
                    _logger.LogError(unlockEx, "Failed to release database migration advisory lock explicitly. Postgres will release it upon connection closure.");
                }
            }
        }
    }

    public async Task SeedAsync()
    {
        await SeedRolesAsync();
        await SeedAdminUserAsync();
    }

    private async Task SeedRolesAsync()
    {
        string[] roles = [Roles.Admin, Roles.Organizer, Roles.Customer];
        foreach (string role in roles)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                IdentityResult result = await _roleManager.CreateAsync(new IdentityRole<Guid>(role));
                if (!result.Succeeded)
                {
                    string errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    _logger.LogCritical("Failed to create role {Role}: {Errors}", role, errors);
                    throw new InvalidOperationException($"Failed to create role {role}. Errors: {errors}");
                }
                _logger.LogInformation("System role '{Role}' seeded successfully.", role);
            }
        }
    }

    private async Task SeedAdminUserAsync()
    {
        const string adminEmail = "admin@example.com";
        ApplicationUser? adminUser = await _userManager.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Administrator",
                CreatedAt = _timeProvider.GetUtcNow()
            };

            string adminPassword = _configuration["Seed:AdminPassword"]
                ?? throw new InvalidOperationException("Configuration value 'Seed:AdminPassword' is missing.");

            IdentityResult result = await _userManager.CreateAsync(adminUser, adminPassword);
            if (result.Succeeded)
            {
                _ = await _userManager.AddToRoleAsync(adminUser, Roles.Admin);
                _logger.LogInformation("Default administrator user seeded successfully.");
            }
            else
            {
                string errors = string.Join(", ", result.Errors.Select(e => e.Description));
                _logger.LogCritical("Failed to seed admin user: {Errors}", errors);
                throw new InvalidOperationException($"Failed to seed admin user. Errors: {errors}");
            }
        }
    }
}