using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using EventTicketing.Presentation.Controllers;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class ConcurrencyScenariosTests : IntegrationTestBase
{
    public ConcurrencyScenariosTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ConcurrentBooking_LastTicket_OnlyOneSucceeds_AndRemainingIsZero()
    {
        // Arrange
        var organizerId = Guid.NewGuid();

        // Явный возврат значений через ExecuteDbContextAsync<T>
        var (eventId, ticketTypeId) = await ExecuteDbContextAsync(async db =>
        {
            var ev = new EventBuilder(TimeProvider)
                .WithOrganizer(organizerId)
                .WithTicketType(tt => tt.WithName("VIP").WithQuantity(1).WithPrice(100))
                .Build();
            db.Events.Add(ev);
            await db.SaveChangesAsync();
            return (ev.Id, ev.TicketTypes.First().Id);
        });

        var request = new CreateBookingRequest(eventId, ticketTypeId, 1);
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        // Act: два параллельных запроса
        var task1 = TryBook(user1, request);
        var task2 = TryBook(user2, request);
        await Task.WhenAll(task1, task2);

        var results = new[] { task1.Result, task2.Result };

        // Assert: ровно один успех, одна ошибка
        results.Should().ContainSingle(r => r.IsSuccess);
        results.Should().ContainSingle(r => !r.IsSuccess);

        results.Single(r => r.IsSuccess).StatusCode.Should().Be(HttpStatusCode.Created);

        await ExecuteDbContextAsync(async db =>
        {
            var ticketType = await db.TicketTypes.FindAsync(ticketTypeId);
            ticketType!.Remaining.Should().Be(0);

            var bookings = await db.Bookings.ToListAsync();
            bookings.Should().HaveCount(1);
        });
    }

    private async Task<(bool IsSuccess, HttpStatusCode StatusCode)> TryBook(Guid userId, CreateBookingRequest request)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.Add("X-User-Id", userId.ToString());
        httpRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var response = await Client.SendAsync(httpRequest);
        return (response.IsSuccessStatusCode, response.StatusCode);
    }
}