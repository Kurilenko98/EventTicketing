using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace EventTicketing.IntegrationTests;

[CollectionDefinition(nameof(IntegrationTestCollection))]
public class IntegrationTestCollection : ICollectionFixture<CustomWebApplicationFactory> { }

[Collection(nameof(IntegrationTestCollection))]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    private readonly IServiceScope _scope;
    protected readonly CustomWebApplicationFactory Factory;
    protected readonly HttpClient Client;
    protected IServiceProvider Services => _scope.ServiceProvider;
    protected FakeTimeProvider TimeProvider => Factory.TimeProvider;

    protected IntegrationTestBase(CustomWebApplicationFactory factory)
    {
        Factory = factory;
        _scope = factory.Services.CreateScope();
        Client = factory.HttpClient;
    }

    public virtual async Task InitializeAsync()
    {
        // Очищаем таблицы данных. Схема БД остается целой.
        await Factory.ResetDatabaseAsync();

        using var scope = Factory.Services.CreateScope();
        var initializer = scope.ServiceProvider.GetRequiredService<IDbInitializer>();

        // Накатываем ТОЛЬКО данные (роли + админ), никакой работы со схемой!
        await initializer.SeedAsync();
    }
    //public virtual async Task InitializeAsync()
    //{
    //    await Factory.ResetDatabaseAsync();

    //    Повторно создаём роли после очистки базы
    //    using var scope = Factory.Services.CreateScope();
    //    var initializer = scope.ServiceProvider.GetRequiredService<IDbInitializer>();
    //    await initializer.SeedRolesAsync();
    //}

    public virtual async Task DisposeAsync()
    {
        _scope.Dispose();
        await Task.CompletedTask;
    }

    protected async Task ExecuteDbContextAsync(Func<AppDbContext, Task> action)
    {
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await action(dbContext);
    }

    protected async Task<T> ExecuteDbContextAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await action(dbContext);
    }


    protected async Task ProcessOutboxMessagesAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var job = scope.ServiceProvider.GetRequiredService<OutboxProcessorJob>();
        await job.ProcessAsync();
    }

    protected async Task ProcessExpiredBookingsAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var expiryService = scope.ServiceProvider.GetRequiredService<IBookingExpiryService>();
        await expiryService.ProcessExpiredBookingsAsync(CancellationToken.None);
    }

}