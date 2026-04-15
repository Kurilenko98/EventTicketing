using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class BackgroundJobTests : IntegrationTestBase
{
    public BackgroundJobTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ExpiredBooking_ShouldBeReleasedAutomatically()
    {
        // 1. Arrange: Создаем данные в чистом scope
        var ticketTypeId = await CreateEventAndTicketType(5);
        var userId = Guid.NewGuid();

        await ExecuteDbContextAsync(async context =>
        {
            var tt = await context.TicketTypes.FindAsync(ticketTypeId);
            var booking = new Booking(userId, DateTime.UtcNow.AddMinutes(-1));
            booking.AddItem(ticketTypeId, 2);
            tt!.TryReserve(2); // Теперь изменения точно запишутся в БД
            context.Bookings.Add(booking);
            await context.SaveChangesAsync();
        });

        // 2. Act: Запускаем Job в своем scope
        using (var scope = Factory.Services.CreateScope())
        {
            var job = scope.ServiceProvider.GetRequiredService<BookingExpiryJob>();
            await job.ProcessExpiredBookingsAsync();
        }

        // 3. Assert: Проверяем результат, заново вычитывая данные из базы
        await ExecuteDbContextAsync(async context =>
        {
            var updatedTicketType = await context.TicketTypes.FindAsync(ticketTypeId);
            updatedTicketType!.Remaining.Should().Be(5); // Теперь здесь будет актуальное значение из БД

            var expiredBooking = await context.Bookings.FirstOrDefaultAsync(b => b.UserId == userId);
            expiredBooking!.Status.Should().Be(BookingStatus.Expired);
        });
    }

    private async Task<Guid> CreateEventAndTicketType(int totalQuantity)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var ev = new Event("Test Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", Guid.NewGuid());
        db.Events.Add(ev);
        await db.SaveChangesAsync();

        var ticketType = new TicketType("Standard", 100, totalQuantity, ev.Id);
        db.TicketTypes.Add(ticketType);
        await db.SaveChangesAsync();

        return ticketType.Id;
    }
}