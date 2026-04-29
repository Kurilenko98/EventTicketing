using EventTicketing.Domain.Events;
using EventTicketing.Domain.Outbox;
using EventTicketing.Infrastructure.BackgroundJobs;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class OutboxProcessorJobTests : IntegrationTestBase
{
    public OutboxProcessorJobTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ProcessAsync_ShouldProcessBookingConfirmedEvent()
    {
        // Arrange
        var bookingId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var ticketIds = new List<Guid> { Guid.NewGuid(), Guid.NewGuid() };
        var evt = new BookingConfirmedEvent(bookingId, userId, ticketIds);

        // Используем EventTypeRegistry для получения ключа, как в продакшене
        var key = EventTypeRegistry.GetKey(typeof(BookingConfirmedEvent));
        var message = new OutboxMessage(
            key,
            JsonSerializer.Serialize(evt),
            TimeProvider);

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
}