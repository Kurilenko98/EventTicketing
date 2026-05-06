using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class ConcurrencyTests : IntegrationTestBase
{
    public ConcurrencyTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task DbUpdateConcurrencyException_WhenTwoContextsModifySameTicketType()
    {
        // Arrange
        Guid ticketTypeId;
        using (var arrangeScope = Factory.Services.CreateScope())
        {
            var db = arrangeScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ev = new EventBuilder(TimeProvider)
                .WithTicketType(tt => tt.WithName("VIP").WithPrice(100).WithQuantity(5))
                .Build();
            db.Events.Add(ev);
            await db.SaveChangesAsync();
            ticketTypeId = ev.TicketTypes.First().Id;
        }

        // Act
        using var context1 = Factory.Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();
        using var context2 = Factory.Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();

        var ticket1 = await context1.TicketTypes.FindAsync(ticketTypeId);
        var ticket2 = await context2.TicketTypes.FindAsync(ticketTypeId);
        ticket1.Should().NotBeNull();
        ticket2.Should().NotBeNull();
        ticket1!.TryReserve(1);
        ticket2!.TryReserve(2);

        await context1.SaveChangesAsync();

        // Должно выбросить DbUpdateConcurrencyException при сохранении в context2
        Func<Task> act = async () => await context2.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }
}