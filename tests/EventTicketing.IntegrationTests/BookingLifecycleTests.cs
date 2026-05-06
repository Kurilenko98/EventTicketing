using EventTicketing.Application.Features.Bookings.Commands;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using EventTicketing.IntegrationTests.Helpers;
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
        var createResponse = await Client.PostWithIdempotencyAsync("/api/bookings",
            JsonContent.Create(createRequest), userId: userId.ToString());
        createResponse.EnsureSuccessStatusCode();
        var createResult = await createResponse.Content.ReadFromJsonAsync<CreateBookingResult>();

        // 2. Проверка доступных мест
        await ExecuteDbContextAsync(async db =>
        {
            var ticketType = await db.TicketTypes.FindAsync(ticketTypeId);
            ticketType!.Remaining.Should().Be(3);
        });

        // 3. Подтверждение брони
        var confirmResponse = await Client.PostWithIdempotencyAsync(
            $"/api/bookings/{createResult!.BookingId}/confirm",
            null!,
            userId: userId.ToString());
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
        var cancelResponse = await Client.PostWithIdempotencyAsync(
            $"/api/bookings/{createResult.BookingId}/cancel",
            null!,
            userId: userId.ToString());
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
        var organizerId = Guid.NewGuid();
        var (eventId, ticketTypeId) = await CreateEventAndTicketType(5);

        var userId = Guid.NewGuid();
        var createRequest = new CreateBookingRequest(eventId, ticketTypeId, 2);

        var createResponse = await Client.PostWithIdempotencyAsync("/api/bookings",
            JsonContent.Create(createRequest), userId: userId.ToString());
        createResponse.EnsureSuccessStatusCode();
        var createResult = await createResponse.Content.ReadFromJsonAsync<CreateBookingResult>();

        // Сдвигаем время вперёд за время жизни брони (10 минут)
        TimeProvider.SetUtcNow(TimeProvider.GetUtcNow().AddMinutes(15));

        // Act – пытаемся подтвердить
        var confirmResponse = await Client.PostWithIdempotencyAsync(
            $"/api/bookings/{createResult!.BookingId}/confirm",
            null!,
            userId: userId.ToString());

        // Assert
        confirmResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var errorBody = await confirmResponse.Content.ReadAsStringAsync();
        errorBody.Should().Contain("has expired", because: "the error message should indicate expiry");
    }
}