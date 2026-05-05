using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.IntegrationTests.Auth;
using EventTicketing.IntegrationTests.Builders;
using EventTicketing.Presentation.Controllers;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class IdempotencyConcurrencyTests : IntegrationTestBase
{
    public IdempotencyConcurrencyTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ConcurrentRequests_WithSameIdempotencyKey_CreatesOnlyOneBooking()
    {
        // Arrange – создаём событие с 2 билетами, чтобы точно хватило на два запроса,
        // но идемпотентность должна предотвратить дублирование даже при достаточном остатке
        var organizerId = Guid.NewGuid();
        var (eventId, ticketTypeId) = await ExecuteDbContextAsync(async db =>
        {
            var ev = new EventBuilder(TimeProvider)
                .WithOrganizer(organizerId)
                .WithTicketType(tt => tt.WithName("Standard").WithQuantity(5).WithPrice(100))
                .Build();
            db.Events.Add(ev);
            await db.SaveChangesAsync();
            return (ev.Id, ev.TicketTypes.First().Id);
        });

        var request = new CreateBookingRequest(eventId, ticketTypeId, 1);
        var userId = Guid.NewGuid();
        var idempotencyKey = Guid.NewGuid().ToString();

        // Act – два параллельных запроса с одинаковым ключом
        var task1 = SendBookingRequest(userId, request, idempotencyKey);
        var task2 = SendBookingRequest(userId, request, idempotencyKey);
        await Task.WhenAll(task1, task2);

        // Assert
        var responses = new[] { task1.Result, task2.Result };
        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.Created),
            because: "both should return 201 and identical response body");

        // Проверяем, что тело ответа одинаковое (одинаковый BookingId)
        var body1 = await task1.Result.Content.ReadFromJsonAsync<CreateBookingResult>();
        var body2 = await task2.Result.Content.ReadFromJsonAsync<CreateBookingResult>();
        body1!.BookingId.Should().Be(body2!.BookingId);

        // В базе только одна бронь
        await ExecuteDbContextAsync(async db =>
        {
            var bookings = await db.Bookings.ToListAsync();
            bookings.Should().HaveCount(1);
        });
    }

    private async Task<HttpResponseMessage> SendBookingRequest(Guid userId, CreateBookingRequest request, string idempotencyKey)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.Add("X-User-Id", userId.ToString());
        httpRequest.Headers.Add("Idempotency-Key", idempotencyKey);

        return await Client.SendAsync(httpRequest);
    }
}