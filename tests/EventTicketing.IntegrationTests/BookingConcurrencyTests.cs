using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using EventTicketing.IntegrationTests.Helpers;
using EventTicketing.Presentation.Controllers;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class BookingConcurrencyTests : IntegrationTestBase
{
    public BookingConcurrencyTests(CustomWebApplicationFactory factory) : base(factory) { }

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
    public async Task ConcurrentBooking_WhenOneTicketLeft_OnlyOneSucceeds()
    {
        var ticketTypeId = await CreateEventAndTicketType(1);
        var db = Services.GetRequiredService<AppDbContext>();
        var ticketType = await db.TicketTypes.FindAsync(ticketTypeId);
        var eventId = ticketType!.EventId;

        var userId1 = Guid.NewGuid();
        var userId2 = Guid.NewGuid();

        var request = new CreateBookingRequest(eventId, ticketTypeId, 1);

        var task1 = TryBook(userId1, request);
        var task2 = TryBook(userId2, request);

        var results = await Task.WhenAll(task1, task2);

        var successful = results.Where(r => r.IsSuccess).ToList();
        var failed = results.Where(r => !r.IsSuccess).ToList();

        successful.Should().HaveCount(1);
        failed.Should().HaveCount(1);

        successful[0].StatusCode.Should().Be(HttpStatusCode.Created);

        failed[0].StatusCode.Should().Match(status =>
            status == HttpStatusCode.BadRequest || status == HttpStatusCode.Conflict);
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