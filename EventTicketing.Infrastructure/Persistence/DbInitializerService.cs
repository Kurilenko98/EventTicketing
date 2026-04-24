using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.Persistence;

public class DbInitializerService : IDbInitializer
{
    private readonly AppDbContext _dbContext;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<DbInitializerService> _logger;

    public DbInitializerService(
        AppDbContext dbContext,
        RoleManager<IdentityRole<Guid>> roleManager,
        UserManager<ApplicationUser> userManager,
        ILogger<DbInitializerService> logger)
    {
        _dbContext = dbContext;
        _roleManager = roleManager;
        _userManager = userManager;
        _logger = logger;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.ExecuteSqlRawAsync("CREATE SCHEMA IF NOT EXISTS public;", cancellationToken);
        // Применяем миграции
        try
        {
            await _dbContext.Database.MigrateAsync(cancellationToken);
            _logger.LogInformation("Миграции применены успешно.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при применении миграций.");
            throw;
        }

        // Создаём роли
        string[] roles = { Roles.Admin, Roles.Organizer, Roles.Customer };
        foreach (var role in roles)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                var result = await _roleManager.CreateAsync(new IdentityRole<Guid>(role));
                if (!result.Succeeded)
                {
                    var error = $"Не удалось создать роль {role}: {string.Join(", ", result.Errors.Select(e => e.Description))}";
                    _logger.LogCritical(error);
                    throw new Exception(error);
                }
                _logger.LogInformation("Создана роль {Role}", role);
            }
        }

        // Создаём администратора
        var adminEmail = "admin@example.com";
        var adminUser = await _userManager.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Administrator",
                CreatedAt = DateTime.UtcNow
            };
            var result = await _userManager.CreateAsync(adminUser, "Admin123!");
            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(adminUser, Roles.Admin);
                _logger.LogInformation("Администратор создан.");
            }
            else
            {
                var error = $"Не удалось создать администратора: {string.Join(", ", result.Errors.Select(e => e.Description))}";
                _logger.LogCritical(error);
                throw new Exception(error);
            }
        }
    }
}