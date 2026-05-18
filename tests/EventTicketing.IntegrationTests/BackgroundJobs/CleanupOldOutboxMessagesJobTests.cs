using EventTicketing.Domain.Outbox;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventTicketing.IntegrationTests.BackgroundJobs;

public class CleanupOldOutboxMessagesJobTests : IntegrationTestBase
{
    public CleanupOldOutboxMessagesJobTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task CleanupAsync_ShouldRemoveProcessedMessagesOlderThan7Days()
    {
        // Arrange
        var oldProcessed = new OutboxMessage("TestType", "{}", TimeProvider.GetUtcNow() );
        oldProcessed.MarkAsProcessed(TimeProvider.GetUtcNow());
        typeof(OutboxMessage).GetProperty(nameof(OutboxMessage.CreatedAt))
            ?.SetValue(oldProcessed, DateTimeOffset.UtcNow.AddDays(-10));

        var newProcessed = new OutboxMessage("TestType", "{}", TimeProvider.GetUtcNow());
        newProcessed.MarkAsProcessed(TimeProvider.GetUtcNow());

        var pendingMessage = new OutboxMessage("TestType", "{}", TimeProvider.GetUtcNow());

        await ExecuteDbContextAsync(async db =>
        {
            db.OutboxMessages.AddRange(oldProcessed, newProcessed, pendingMessage);
            await db.SaveChangesAsync();
        });

        var job = Services.GetRequiredService<CleanupOldOutboxMessagesJob>();

        // Act
        await job.CleanupAsync();

        // Assert
        await ExecuteDbContextAsync(async db =>
        {
            var messages = await db.OutboxMessages.ToListAsync();
            messages.Should().Contain(m => m.Id == newProcessed.Id, "свежие обработанные сообщения остаются");
            messages.Should().Contain(m => m.Id == pendingMessage.Id, "необработанные сообщения остаются");
            messages.Should().NotContain(m => m.Id == oldProcessed.Id, "старые обработанные сообщения удалены");
        });
    }
}