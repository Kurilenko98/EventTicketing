using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class BackgroundJobTests : IntegrationTestBase
{
    public BackgroundJobTests(CustomWebApplicationFactory factory) : base(factory) { }

    private async Task<Guid> CreateEventAndTicketType(int totalQuantity)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var ev = new EventBuilder(TimeProvider)
            .WithTicketType(tt => tt.WithQuantity(totalQuantity))
            .Build();
        db.Events.Add(ev);
        await db.SaveChangesAsync();

        return ev.TicketTypes.First().Id;
    }

    [Fact]
    public async Task ExpiredBooking_ShouldBeReleasedAutomatically()
    {
        var startTime = TimeProvider.GetUtcNow();
        var ticketTypeId = await CreateEventAndTicketType(5);
        var userId = Guid.NewGuid();

        await ExecuteDbContextAsync(async context =>
        {
            var tt = await context.TicketTypes.FindAsync(ticketTypeId);
            var now = TimeProvider.GetUtcNow().UtcDateTime;
            var booking = new BookingBuilder(TimeProvider)
                .WithUserId(userId)
                .WithCreatedAt(now)
                .WithExpiresAt(now.AddMinutes(10))
                .AddItem(ticketTypeId, 2)
                .Build();
            tt!.TryReserve(2);
            context.Bookings.Add(booking);
            await context.SaveChangesAsync();
        });

        TimeProvider.Advance(TimeSpan.FromMinutes(20));

        using (var scope = Factory.Services.CreateScope())
        {
            var job = scope.ServiceProvider.GetRequiredService<BookingExpiryJob>();
            await job.ProcessExpiredBookingsAsync();
        }

        await ExecuteDbContextAsync(async context =>
        {
            var updatedTicketType = await context.TicketTypes.FindAsync(ticketTypeId);
            updatedTicketType!.Remaining.Should().Be(5);

            var expiredBooking = await context.Bookings.FirstOrDefaultAsync(b => b.UserId == userId);
            expiredBooking!.Status.Should().Be(BookingStatus.Expired);
        });
    }
}