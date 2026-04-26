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

        // Создаем просроченную бронь на 2 билета
        await ExecuteDbContextAsync(async context =>
        {
            var tt = await context.TicketTypes.FindAsync(ticketTypeId);
            var booking = new BookingBuilder(TimeProvider)
                .WithUserId(userId)
                .WithExpiresAt(now.AddMinutes(-5)) // Уже просрочена
                .AddItem(ticketTypeId, 2)
                .Build();

            tt!.TryReserve(2); // Осталось 8
            context.Bookings.Add(booking);
            await context.SaveChangesAsync();
        });

        // Начинаем процесс отмены в джобе, но имитируем вмешательство "извне"
        // Для этого мы воспользуемся тем, что джоб создает свой scope.

        using (var scope = Factory.Services.CreateScope())
        {
            var job = scope.ServiceProvider.GetRequiredService<BookingExpiryJob>();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Эмулируем ситуацию: джоб запускается
            // Но прямо перед SaveChanges в джобе, мы "крадем" билеты в другом контексте
            await ExecuteDbContextAsync(async otherContext =>
            {
                var tt = await otherContext.TicketTypes.FindAsync(ticketTypeId);
                tt!.TryReserve(1); // Меняем xmin (версию) в базе
                await otherContext.SaveChangesAsync();
            });

            // Act
            // Теперь запускаем джоб. Благодаря Polly, он встретит конфликт, 
            // сделает Retry, перечитает TicketType и успешно применит Expire.
            await job.ProcessExpiredBookingsAsync();
        }

        // Assert
        await ExecuteDbContextAsync(async context =>
        {
            var tt = await context.TicketTypes.FindAsync(ticketTypeId);
            // Было 10. Забронировали 2 (осталось 8). 
            // Конкурентно украли 1 (осталось 7). 
            // Джоб вернул 2. Итог: 7 + 2 = 9.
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