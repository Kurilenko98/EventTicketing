using EventTicketing.Domain.Outbox;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class OutboxProcessorJobTests : IntegrationTestBase
{
    public OutboxProcessorJobTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ProcessAsync_ShouldMarkMessagesAsProcessed()
    {
        var message = new OutboxMessage("TestEvent", "{\"data\":1}");
        await ExecuteDbContextAsync(async db =>
        {
            db.OutboxMessages.Add(message);
            await db.SaveChangesAsync();
        });

        using var scope = Factory.Services.CreateScope();
        var job = scope.ServiceProvider.GetRequiredService<OutboxProcessorJob>();
        await job.ProcessAsync();

        await ExecuteDbContextAsync(async db =>
        {
            var processed = await db.OutboxMessages.FirstOrDefaultAsync(m => m.Id == message.Id);
            processed!.ProcessedAt.Should().NotBeNull();
            processed!.Error.Should().BeNull();
        });
    }
}