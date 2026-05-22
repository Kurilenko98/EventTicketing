using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Persistence.Outbox;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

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
            db.IdempotentRequests.Add(new IdempotentRequest(oldKey, "{}", DateTime.UtcNow.AddDays(-3)));
            db.IdempotentRequests.Add(new IdempotentRequest(newKey, "{}", DateTime.UtcNow));
            await db.SaveChangesAsync();
        });

        var job = Services.GetRequiredService<IdempotentKeyCleanupJob>();

        // Act
        await job.CleanupAsync();

        // Assert
        await ExecuteDbContextAsync(async db =>
        {
            var oldRecord = await db.IdempotentRequests.FirstOrDefaultAsync(r => r.Key == oldKey);
            oldRecord.Should().BeNull("записи старше 48 часов должны удаляться");

            var newRecord = await db.IdempotentRequests.FirstOrDefaultAsync(r => r.Key == newKey);
            newRecord.Should().NotBeNull("свежие записи не должны удаляться");
        });
    }
}