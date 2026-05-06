using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.IntegrationTests.Builders;
using EventTicketing.IntegrationTests.Helpers;
using EventTicketing.Presentation.Controllers;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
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
        var organizerId = Guid.NewGuid();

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

        var results = await Task.WhenAll(
            TryBook(user1, request),
            TryBook(user2, request));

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