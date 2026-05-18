using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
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

    private async Task<(Guid EventId, Guid TicketTypeId)> CreateEventAndTicketTypeAsync(
        Guid organizerId, int totalQuantity)
    {
        var eventId = Guid.Empty;
        var ticketTypeId = Guid.Empty;

        // Переиспользуем базовый механизм работы с контекстом для соблюдения DRY
        await ExecuteDbContextAsync(async db =>
        {
            var ev = new EventBuilder(TimeProvider)
                .WithOrganizer(organizerId)
                .WithTicketType(tt => tt.WithName("Standard").WithQuantity(totalQuantity).WithPrice(100))
                .Build();

            db.Events.Add(ev);
            await db.SaveChangesAsync();

            eventId = ev.Id;
            ticketTypeId = ev.TicketTypes.First().Id;
        });

        return (eventId, ticketTypeId);
    }

    [Fact]
    public async Task ConcurrentRequests_WithSameIdempotencyKey_CreatesOnlyOneBooking()
    {
        // Arrange
        var organizerId = Guid.NewGuid();
        var (eventId, ticketTypeId) = await CreateEventAndTicketTypeAsync(organizerId, totalQuantity: 5);

        var request = new CreateBookingRequest(eventId, ticketTypeId, 1);
        var userId = Guid.NewGuid();
        var idempotencyKey = Guid.NewGuid().ToString();

        // Act — два параллельных запроса с идентичным ключом идемпотентности
        var task1 = SendBookingRequestAsync(userId, request, idempotencyKey);
        var task2 = SendBookingRequestAsync(userId, request, idempotencyKey);
        var responses = await Task.WhenAll(task1, task2);

        // Assert — Использование унифицированного FluentAssertions с жестким контролем контракта
        responses.Should().HaveCount(2);

        responses.Should().OnlyContain(r =>
            r.StatusCode == HttpStatusCode.Created || r.StatusCode == HttpStatusCode.Conflict,
            "concurrent requests under race condition must either fetch cached result (201) or be rejected as conflict (409)");

        responses.Should().Contain(r => r.StatusCode == HttpStatusCode.Created,
            "at least one concurrent request must successfully process and create the booking");

        // Инвариант: в системе должна быть создана строго одна бронь
        await ExecuteDbContextAsync(async db =>
        {
            var bookings = await db.Bookings.ToListAsync();
            bookings.Should().ContainSingle("database must preserve strict atomicity and avoid duplicate booking creation");
        });
    }

    private async Task<HttpResponseMessage> SendBookingRequestAsync(
        Guid userId, CreateBookingRequest request, string idempotencyKey)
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