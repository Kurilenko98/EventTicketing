using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Constants;
using EventTicketing.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Security.Cryptography;
using System.Text;

namespace EventTicketing.Infrastructure.Persistence;

public class DbInitializerService : IDbInitializer
{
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
        _dbContext = dbContext;
        _roleManager = roleManager;
        _userManager = userManager;
        _timeProvider = timeProvider;
        _logger = logger;
        _configuration = configuration;
    }


    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.ExecuteSqlRawAsync("CREATE SCHEMA IF NOT EXISTS public;", cancellationToken);

        var connection = (NpgsqlConnection)_dbContext.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);

        int lockId = GetDeterministicLockId(_dbContext.Database.GetConnectionString()!);

        await using var lockCmd = new NpgsqlCommand($"SELECT pg_try_advisory_lock({lockId})", connection);
        var isLocked = (bool?)await lockCmd.ExecuteScalarAsync(cancellationToken) ?? false;

        if (!isLocked)
        {
            _logger.LogWarning("Database migration lock held by another process. Skipping initialization.");
            return;
        }

        try
        {
            await _dbContext.Database.MigrateAsync(cancellationToken);
            _logger.LogInformation("Pending migrations applied.");

            await SeedRolesAsync();
            await SeedAdminUserAsync();
            _logger.LogInformation("Database initialized and seeded successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Failed to initialize database.");
            throw;
        }
        finally
        {
            await using var unlockCmd = new NpgsqlCommand($"SELECT pg_advisory_unlock({lockId})", connection);
            await unlockCmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    public async Task SeedRolesAsync()
    {
        string[] roles = { Roles.Admin, Roles.Organizer, Roles.Customer };
        foreach (var role in roles)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                var result = await _roleManager.CreateAsync(new IdentityRole<Guid>(role));
                if (!result.Succeeded)
                {
                    var error = $"Failed to create role {role}: {string.Join(", ", result.Errors.Select(e => e.Description))}";
                    _logger.LogCritical(error);
                    throw new Exception(error);
                }
                _logger.LogInformation("Created role {Role}", role);
            }
        }
    }

    private async Task SeedAdminUserAsync()
    {
        var adminEmail = "admin@example.com";
        var adminUser = await _userManager.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Administrator",
                CreatedAt = _timeProvider.GetUtcNow()
            };

            var adminPassword = _configuration["Seed:AdminPassword"]
    ?? throw new InvalidOperationException("Seed:AdminPassword must be configured.");
            var result = await _userManager.CreateAsync(adminUser, adminPassword);
            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(adminUser, Roles.Admin);
                _logger.LogInformation("Administrator user created.");
            }
            else
            {
                var error = $"Failed to create admin user: {string.Join(", ", result.Errors.Select(e => e.Description))}";
                _logger.LogCritical(error);
                throw new Exception(error);
            }
        }
    }

    private static int GetDeterministicLockId(string connectionString)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(connectionString));
        return BitConverter.ToInt32(hash, 0);
    }
}