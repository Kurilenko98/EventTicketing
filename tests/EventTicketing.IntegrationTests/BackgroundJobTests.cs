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

    [Fact]
    public async Task ExpiredBooking_ConcurrentModification_ShouldRetryAndSucceed()
    {
        // Arrange
        var ticketTypeId = await CreateEventAndTicketType(10);
        var userId = Guid.NewGuid();
        var now = TimeProvider.GetUtcNow().UtcDateTime;

        // Создаём бронь (она будет жить 10 минут)
        var bookingId = Guid.NewGuid();
        await ExecuteDbContextAsync(async context =>
        {
            var tt = await context.TicketTypes.FindAsync(ticketTypeId);
            var booking = new BookingBuilder(TimeProvider)
                .WithUserId(userId)
                .AddItem(ticketTypeId, 2)
                .Build();

            tt!.TryReserve(2); // Осталось 8
            context.Bookings.Add(booking);
            await context.SaveChangesAsync();
            bookingId = booking.Id;
        });

        // Сдвигаем время, чтобы бронь "истекла"
        TimeProvider.SetUtcNow(TimeProvider.GetUtcNow().AddMinutes(15));

        // Эмулируем конкурентное изменение: кто-то бронирует один билет до того, как джоб обработает
        await ExecuteDbContextAsync(async otherContext =>
        {
            var tt = await otherContext.TicketTypes.FindAsync(ticketTypeId);
            tt!.TryReserve(1);
            await otherContext.SaveChangesAsync();
        });

        // Act
        using (var scope = Factory.Services.CreateScope())
        {
            var job = scope.ServiceProvider.GetRequiredService<BookingExpiryJob>();
            await job.ProcessExpiredBookingsAsync();
        }

        await ProcessOutboxMessagesAsync();

        // Assert
        await ExecuteDbContextAsync(async context =>
        {
            var tt = await context.TicketTypes.FindAsync(ticketTypeId);
            // Было 10. Бронь зарезервировала 2 (осталось 8). Конкурентно зарезервировали 1 (осталось 7). Джоб вернул 2. Итог: 7 + 2 = 9.
            tt!.Remaining.Should().Be(9);

            var booking = await context.Bookings.FirstOrDefaultAsync(b => b.UserId == userId);
            booking!.Status.Should().Be(BookingStatus.Expired);
        });
    }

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
}