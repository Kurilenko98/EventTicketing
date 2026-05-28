// tests/EventTicketing.IntegrationTests/BackgroundJobs/IdempotentKeyCleanupJobTests.cs
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence.Outbox;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicketing.IntegrationTests.BackgroundJobs;

public class IdempotentKeyCleanupJobTests : IntegrationTestBase
{
    public IdempotentKeyCleanupJobTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task CleanupAsync_ShouldRemoveKeysOlderThan48Hours()
    {
        // Arrange
        var oldKey = "old-key-" + Guid.NewGuid();
        var newKey = "new-key-" + Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            // Старый ключ: создан 3 дня назад, тайм-аут блокировки истёк
            var oldRequest = new IdempotentRequest(oldKey, DateTime.UtcNow.AddDays(-3), TimeSpan.FromMinutes(2));
            db.IdempotentRequests.Add(oldRequest);

            // Новый ключ: только что создан
            var newRequest = new IdempotentRequest(newKey, DateTime.UtcNow, TimeSpan.FromMinutes(2));
            db.IdempotentRequests.Add(newRequest);

            await db.SaveChangesAsync();
        });

        var job = Services.GetRequiredService<IdempotentKeyCleanupJob>();

        // Act
        await job.CleanupAsync();

        // Assert
        await ExecuteDbContextAsync(async db =>
        {
            var oldRecord = await db.IdempotentRequests.FirstOrDefaultAsync(r => r.Key == oldKey);
            oldRecord.Should().BeNull("старый ключ должен быть удалён");

            var newRecord = await db.IdempotentRequests.FirstOrDefaultAsync(r => r.Key == newKey);
            newRecord.Should().NotBeNull("свежий ключ не должен удаляться");
        });
    }
}