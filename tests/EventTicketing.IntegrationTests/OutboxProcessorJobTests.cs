// tests/EventTicketing.IntegrationTests/OutboxProcessorJobTests.cs
using EventTicketing.Domain.Events;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Outbox;
using EventTicketing.Infrastructure.Persistence.Outbox;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace EventTicketing.IntegrationTests;

public class OutboxProcessorJobTests : IntegrationTestBase
{
    public OutboxProcessorJobTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ProcessAsync_ShouldProcessBookingConfirmedEvent()
    {
        // Arrange
        var registry = Services.GetRequiredService<IEventTypeRegistry>();
        var bookingId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var ticketIds = new List<Guid> { Guid.NewGuid(), Guid.NewGuid() };
        var evt = new BookingConfirmedEvent(bookingId, userId, ticketIds);

        var key = registry.GetKey(typeof(BookingConfirmedEvent));
        var message = new OutboxMessage(
            Guid.NewGuid(),
            key,
            JsonSerializer.Serialize(evt),
            TimeProvider.GetUtcNow());

        await ExecuteDbContextAsync(async db =>
        {
            db.OutboxMessages.Add(message);
            await db.SaveChangesAsync();
        });

        // Act
        using var scope = Factory.Services.CreateScope();
        var job = scope.ServiceProvider.GetRequiredService<OutboxProcessorJob>();
        await job.ProcessAsync();

        // Assert
        await ExecuteDbContextAsync(async db =>
        {
            var processed = await db.OutboxMessages.FirstOrDefaultAsync(m => m.Id == message.Id);
            processed!.ProcessedAt.Should().NotBeNull();
            processed!.Error.Should().BeNull();
        });
    }

    [Fact]
    public async Task ProcessAsync_WithParallelInstances_EachMessageProcessedOnce()
    {
        // Arrange
        var registry = Services.GetRequiredService<IEventTypeRegistry>();
        var messageIds = new List<Guid>();
        await ExecuteDbContextAsync(async db =>
        {
            for (int i = 0; i < 20; i++)
            {
                var evt = new BookingConfirmedEvent(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    new List<Guid> { Guid.NewGuid() });
                var msg = new OutboxMessage(
                    evt.MessageId,
                    registry.GetKey(typeof(BookingConfirmedEvent)),
                    JsonSerializer.Serialize(evt),
                    TimeProvider.GetUtcNow());
                db.OutboxMessages.Add(msg);
                messageIds.Add(msg.Id);
            }
            await db.SaveChangesAsync();
        });

        // Act
        await using var scope1 = Factory.Services.CreateAsyncScope();
        await using var scope2 = Factory.Services.CreateAsyncScope();

        var job1 = scope1.ServiceProvider.GetRequiredService<OutboxProcessorJob>();
        var job2 = scope2.ServiceProvider.GetRequiredService<OutboxProcessorJob>();

        var task1 = job1.ProcessAsync();
        var task2 = job2.ProcessAsync();
        await Task.WhenAll(task1, task2);

        // Assert
        await ExecuteDbContextAsync(async db =>
        {
            var inboxIds = await db.InboxMessages.Select(i => i.MessageId).ToListAsync();
            inboxIds.Should().BeEquivalentTo(messageIds);
            inboxIds.Should().HaveSameCount(messageIds);

            var statuses = await db.OutboxMessages.Select(m => m.Status).ToListAsync();
            statuses.Should().AllBeEquivalentTo(OutboxMessageStatus.Processed);
        });
    }

    [Fact]
    public async Task ProcessAsync_ShouldRecoverStaleMessages()
    {
        // Arrange
        var registry = Services.GetRequiredService<IEventTypeRegistry>();
        await ExecuteDbContextAsync(async db =>
        {
            var evt = new BookingConfirmedEvent(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new List<Guid> { Guid.NewGuid() });
            var msg = new OutboxMessage(
                Guid.NewGuid(),
                registry.GetKey(typeof(BookingConfirmedEvent)),
                JsonSerializer.Serialize(evt),
                TimeProvider.GetUtcNow());
            db.OutboxMessages.Add(msg);
            await db.SaveChangesAsync();
        });

        var job = Services.GetRequiredService<OutboxProcessorJob>();
        await job.ProcessAsync();

        // Assert
        await ExecuteDbContextAsync(async db =>
        {
            var msg = await db.OutboxMessages.FirstAsync();
            msg.Status.Should().Be(OutboxMessageStatus.Processed);
        });
    }
}