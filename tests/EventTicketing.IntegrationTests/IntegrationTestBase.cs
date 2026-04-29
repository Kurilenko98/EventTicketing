using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Constants;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace EventTicketing.IntegrationTests;

[CollectionDefinition(nameof(IntegrationTestCollection))]
public class IntegrationTestCollection : ICollectionFixture<CustomWebApplicationFactory> { }

[Collection(nameof(IntegrationTestCollection))]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected readonly CustomWebApplicationFactory Factory;
    protected readonly HttpClient Client;
    protected readonly IServiceProvider Services;
    protected FakeTimeProvider TimeProvider => Factory.TimeProvider;

    protected IntegrationTestBase(CustomWebApplicationFactory factory)
    {
        Factory = factory;
        Client = factory.HttpClient;
        Services = factory.Services.CreateScope().ServiceProvider;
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

    public virtual async Task InitializeAsync()
    {
        await Factory.ResetDatabaseAsync();
        using var scope = Factory.Services.CreateScope();
        var initializer = scope.ServiceProvider.GetRequiredService<IDbInitializer>();
        await initializer.SeedRolesAsync();
    }
    protected async Task ProcessOutboxMessagesAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var job = scope.ServiceProvider.GetRequiredService<OutboxProcessorJob>();
        await job.ProcessAsync();
    }


    public virtual Task DisposeAsync() => Task.CompletedTask;
}