using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.Persistence;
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

        var ev = new Event("Test Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Location", Guid.NewGuid());
        db.Events.Add(ev);
        await db.SaveChangesAsync();

        var ticketType = new TicketType("Standard", 100, totalQuantity, ev.Id);
        db.TicketTypes.Add(ticketType);
        await db.SaveChangesAsync();

        return ticketType.Id;
    }

    [Fact]
    public async Task ConcurrentBooking_WhenOneTicketLeft_OnlyOneSucceeds()
    {
        // Arrange
        var ticketTypeId = await CreateEventAndTicketType(1);
        var db = Services.GetRequiredService<AppDbContext>();
        var ticketType = await db.TicketTypes.FindAsync(ticketTypeId);
        var eventId = ticketType!.EventId;

        var userId1 = Guid.NewGuid();
        var userId2 = Guid.NewGuid();

        var request = new CreateBookingRequest(eventId, ticketTypeId, 1);

        // Act: два параллельных запроса
        var task1 = TryBook(userId1, request);
        var task2 = TryBook(userId2, request);

        var results = await Task.WhenAll(task1, task2);

        // Assert
        results.Count(r => r.IsSuccess).Should().Be(1);
        results.Count(r => !r.IsSuccess).Should().Be(1);
    }

    private async Task<(bool IsSuccess, HttpStatusCode StatusCode)> TryBook(Guid userId, CreateBookingRequest request)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.Add("X-User-Id", userId.ToString());

        var response = await Client.SendAsync(httpRequest);
        return (response.IsSuccessStatusCode, response.StatusCode);
    }
}