using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Identity;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EventTicketing.Infrastructure.Persistence;

public class DbInitializer : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DbInitializer> _logger;

    public DbInitializer(IServiceProvider serviceProvider, ILogger<DbInitializer> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // Применяем миграции
        try
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
            _logger.LogInformation("Миграции применены успешно.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при применении миграций.");
            throw;
        }

        // Создаём роли
        string[] roles = { "Admin", "Organizer", "Customer" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(new IdentityRole<Guid>(role));
                if (!result.Succeeded)
                {
                    var error = $"Не удалось создать роль {role}: {string.Join(", ", result.Errors.Select(e => e.Description))}";
                    _logger.LogCritical(error);
                    throw new Exception(error); // Делаем ошибку фатальной
                }
                _logger.LogInformation("Создана роль {Role}", role);
            }
        }

        // Создаём администратора
        var adminEmail = "admin@example.com";
        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Administrator",
                CreatedAt = DateTime.UtcNow
            };
            var result = await userManager.CreateAsync(adminUser, "Admin123!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, "Admin");
                _logger.LogInformation("Администратор создан.");
            }
            else
            {
                var error = $"Не удалось создать администратора: {string.Join(", ", result.Errors.Select(e => e.Description))}";
                _logger.LogCritical(error);
                throw new Exception(error); // Делаем ошибку фатальной
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}