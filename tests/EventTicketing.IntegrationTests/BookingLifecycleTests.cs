using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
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

public class BookingLifecycleTests : IntegrationTestBase
{
    public BookingLifecycleTests(CustomWebApplicationFactory factory) : base(factory) { }

    private async Task<(Guid EventId, Guid TicketTypeId)> CreateEventAndTicketType(int totalQuantity)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var ev = new EventBuilder(TimeProvider)
            .WithTicketType(tt => tt.WithQuantity(totalQuantity))
            .Build();
        db.Events.Add(ev);
        await db.SaveChangesAsync();

        return (ev.Id, ev.TicketTypes.First().Id);
    }

    [Fact]
    public async Task FullBookingLifecycle_ShouldSucceed()
    {
        var (eventId, ticketTypeId) = await CreateEventAndTicketType(5);
        var userId = Guid.NewGuid();
        var createRequest = new CreateBookingRequest(eventId, ticketTypeId, 2);

        // 1. Создание брони
        using var createHttpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(createRequest)
        };
        createHttpRequest.Headers.Add("X-User-Id", userId.ToString());
        createHttpRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var createResponse = await Client.SendAsync(createHttpRequest);
        createResponse.EnsureSuccessStatusCode();
        var createResult = await createResponse.Content.ReadFromJsonAsync<CreateBookingResult>();

        // 2. Проверка доступных мест
        await ExecuteDbContextAsync(async db =>
        {
            var ticketType = await db.TicketTypes.FindAsync(ticketTypeId);
            ticketType!.Remaining.Should().Be(3);
        });

        // 3. Подтверждение брони
        using var confirmRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/bookings/{createResult!.BookingId}/confirm");
        confirmRequest.Headers.Add("X-User-Id", userId.ToString());
        confirmRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var confirmResponse = await Client.SendAsync(confirmRequest);
        if (!confirmResponse.IsSuccessStatusCode)
        {
            var errorBody = await confirmResponse.Content.ReadAsStringAsync();
            throw new Exception($"Confirm failed. Error: {errorBody}");
        }
        var confirmResult = await confirmResponse.Content.ReadFromJsonAsync<ConfirmBookingResult>();
        confirmResult!.TicketNumbers.Should().HaveCount(2);

        // 4. Проверка статуса брони и билетов
        await ExecuteDbContextAsync(async db =>
        {
            var booking = await db.Bookings.FindAsync(createResult.BookingId);
            booking!.Status.Should().Be(BookingStatus.Confirmed);
            var tickets = await db.Tickets.Where(t => t.BookingId == booking.Id).ToListAsync();
            tickets.Should().HaveCount(2);
        });

        // 5. Отмена брони
        using var cancelRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/bookings/{createResult.BookingId}/cancel");
        cancelRequest.Headers.Add("X-User-Id", userId.ToString());
        cancelRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var cancelResponse = await Client.SendAsync(cancelRequest);
        cancelResponse.EnsureSuccessStatusCode();

        // Даём Outbox обработать событие
        await ProcessOutboxMessagesAsync();

        // 6. Проверка финального состояния
        await ExecuteDbContextAsync(async db =>
        {
            var ticketType = await db.TicketTypes.FindAsync(ticketTypeId);
            ticketType!.Remaining.Should().Be(5); // Места вернулись

            var booking = await db.Bookings.FindAsync(createResult.BookingId);
            booking!.Status.Should().Be(BookingStatus.Cancelled);
        });

        await ExecuteDbContextAsync(async db =>
        {
            var tickets = await db.Tickets
                .Where(t => t.BookingId == createResult.BookingId)
                .ToListAsync();
            tickets.Should().NotBeEmpty();
            tickets.Should().OnlyContain(t => t.Status == TicketStatus.Refunded);
        });
    }
    [Fact]
    public async Task ConfirmExpiredBooking_ShouldFailWithBusinessRuleViolation()
    {
        // Arrange
        var organizerId = Guid.NewGuid();
        var (eventId, ticketTypeId) = await CreateEventAndTicketType(5);

        var userId = Guid.NewGuid();
        var createRequest = new CreateBookingRequest(eventId, ticketTypeId, 2);
        using var createHttpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(createRequest)
        };
        createHttpRequest.Headers.Add("X-User-Id", userId.ToString());
        createHttpRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var createResponse = await Client.SendAsync(createHttpRequest);
        createResponse.EnsureSuccessStatusCode();
        var createResult = await createResponse.Content.ReadFromJsonAsync<CreateBookingResult>();

        // Сдвигаем время вперёд за время жизни брони (10 минут)
        TimeProvider.SetUtcNow(TimeProvider.GetUtcNow().AddMinutes(15));

        // Act – пытаемся подтвердить
        using var confirmRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/bookings/{createResult!.BookingId}/confirm");
        confirmRequest.Headers.Add("X-User-Id", userId.ToString());
        confirmRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var confirmResponse = await Client.SendAsync(confirmRequest);

        // Assert
        confirmResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var errorBody = await confirmResponse.Content.ReadAsStringAsync();
        errorBody.Should().Contain("has expired", because: "the error message should indicate expiry");
    }
}