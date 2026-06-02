using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Domain.Constants;
using EventTicketing.Infrastructure.BackgroundJobs;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using EventTicketing.IntegrationTests.Helpers;
using EventTicketing.Presentation.Models.Requests;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace EventTicketing.IntegrationTests;

public class CachingTests : IntegrationTestBase
{
    public CachingTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task EventDetailsCache_InvalidatesOnUpdate()
    {
        var organizerId = Guid.NewGuid();

        var ev = new EventBuilder(TimeProvider)
            .WithTitle("Cached Event")
            .WithOrganizer(organizerId)
            .WithTicketType(tt => tt.WithName("Standard").WithPrice(100).WithQuantity(10))
            .Build();
        var ticketType = ev.TicketTypes.First();

        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Events.Add(ev);
            await db.SaveChangesAsync();
        }

        // Первый запрос
        var response1 = await Client.GetAsync($"/api/events/{ev.Id}");
        response1.EnsureSuccessStatusCode();
        var event1 = await response1.Content.ReadFromJsonAsync<EventDetailDto>();
        event1!.Title.Should().Be("Cached Event");

        // Второй запрос
        var response2 = await Client.GetAsync($"/api/events/{ev.Id}");
        var event2 = await response2.Content.ReadFromJsonAsync<EventDetailDto>();
        event2!.Title.Should().Be("Cached Event");

        // Обновление через API
        var updateCommand = new UpdateEventCommand(
            ev.Id,
            "Updated Title",
            ev.Description,
            ev.StartDate,
            ev.EndDate,
            ev.Location,
            new List<TicketTypeCommandInput>
            {
                new TicketTypeCommandInput(ticketType.Id, "VIP", 200, 5)
            },
            Guid.NewGuid().ToString());

        var updateResponse = await Client.PutWithIdempotencyAsync(
            $"/api/events/{ev.Id}",
            JsonContent.Create(updateCommand),
            userId: organizerId.ToString(),
            roles: Roles.Organizer);

        updateResponse.EnsureSuccessStatusCode();


        if (!updateResponse.IsSuccessStatusCode)
        {
            var errorContent = await updateResponse.Content.ReadAsStringAsync();
            throw new Exception($"Update failed with status {updateResponse.StatusCode}: {errorContent}");
        }
        await ProcessOutboxMessagesAsync();

        // Третий запрос — кэш сброшен
        var response3 = await Client.GetAsync($"/api/events/{ev.Id}");
        var event3 = await response3.Content.ReadFromJsonAsync<EventDetailDto>();
        event3!.Title.Should().Be("Updated Title");
    }

    [Fact]
    public async Task GetEvents_WithInvalidPagination_ReturnsBadRequest()
    {
        var response = await Client.GetAsync("/api/events?pageNumber=0&pageSize=10");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Page number must be greater than or equal to 1.");
    }

    private async Task<(Guid EventId, Guid TicketTypeId)> CreateEventAndTicketType(int quantity, Guid organizerId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ev = new EventBuilder(TimeProvider)
            .WithOrganizer(organizerId)
            .WithTicketType(tt => tt.WithQuantity(quantity))
            .Build();
        db.Events.Add(ev);
        await db.SaveChangesAsync();
        return (ev.Id, ev.TicketTypes.First().Id);
    }

    [Fact]
    public async Task UpdateEvent_WithExistingBookings_ShouldAllowUpdatingEventDetails()
    {
        var organizerId = Guid.NewGuid();
        var (eventId, ticketTypeId) = await CreateEventAndTicketType(5, organizerId);

        var userId = Guid.NewGuid();
        var createRequest = new CreateBookingRequest(eventId, ticketTypeId, 2);
        await Client.PostWithIdempotencyAsync("/api/bookings", JsonContent.Create(createRequest), userId: userId.ToString());

        var updateCommand = new UpdateEventCommand(
            eventId, "Updated Title", "Updated Description",
            DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Updated Location",
            new List<TicketTypeCommandInput>
            {
                new TicketTypeCommandInput(ticketTypeId, "Standard", 100, 5)
            },
            Guid.NewGuid().ToString());

        var updateResponse = await Client.PutWithIdempotencyAsync(
            $"/api/events/{eventId}",
            JsonContent.Create(updateCommand),
            userId: organizerId.ToString(),
            roles: Roles.Organizer);
        updateResponse.EnsureSuccessStatusCode();

        var response = await Client.GetAsync($"/api/events/{eventId}");
        var eventDto = await response.Content.ReadFromJsonAsync<EventDetailDto>();
        eventDto!.Title.Should().Be("Updated Title");
        eventDto.TicketTypes.Should().ContainSingle(tt => tt.Name == "Standard");
    }

    [Fact]
    public async Task UpdateEvent_DeletingTicketTypeWithBookings_ShouldThrowBusinessRuleViolation()
    {
        var organizerId = Guid.NewGuid();
        var (eventId, ticketTypeId) = await CreateEventAndTicketType(5, organizerId);

        var userId = Guid.NewGuid();
        var createRequest = new CreateBookingRequest(eventId, ticketTypeId, 2);
        await Client.PostWithIdempotencyAsync("/api/bookings", JsonContent.Create(createRequest), userId: userId.ToString());

        var updateCommand = new UpdateEventCommand(
            eventId, "Title", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Loc",
            new List<TicketTypeCommandInput>
            {
                new TicketTypeCommandInput(null, "NewType", 50, 10)
            }, Guid.NewGuid().ToString());
        var updateResponse = await Client.PutWithIdempotencyAsync(
            $"/api/events/{eventId}",
            JsonContent.Create(updateCommand),
            userId: organizerId.ToString(),
            roles: Roles.Organizer);

        updateResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var content = await updateResponse.Content.ReadAsStringAsync();
        content.Should().Contain("Cannot delete ticket types that have existing bookings");
    }

    [Fact]
    public async Task UpdateEvent_ChangingQuantity_RecalculatesRemainingCorrectly()
    {
        var organizerId = Guid.NewGuid();
        var (eventId, ticketTypeId) = await CreateEventAndTicketType(10, organizerId);

        var userId = Guid.NewGuid();
        var createRequest = new CreateBookingRequest(eventId, ticketTypeId, 2);
        await Client.PostWithIdempotencyAsync("/api/bookings", JsonContent.Create(createRequest), userId: userId.ToString());

        var updateCommand = new UpdateEventCommand(
            eventId, "New Title", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Loc",
            new List<TicketTypeCommandInput>
            {
                new TicketTypeCommandInput(ticketTypeId, "Standard", 100, 15)
            }, Guid.NewGuid().ToString());

        var updateResponse = await Client.PutWithIdempotencyAsync(
            $"/api/events/{eventId}",
            JsonContent.Create(updateCommand),
            userId: organizerId.ToString(),
            roles: Roles.Organizer);
        updateResponse.EnsureSuccessStatusCode();

        await ExecuteDbContextAsync(async db =>
        {
            var tt = await db.TicketTypes.FindAsync(ticketTypeId);
            tt!.Quantity.Should().Be(15);
            tt!.Remaining.Should().Be(13);
        });
    }
    [Fact]
    public async Task CreateEvent_ShouldAcceptAndReturnDateTimeOffset()
    {
        // Arrange
        var organizerId = Guid.NewGuid();
        var startDate = DateTimeOffset.UtcNow.AddDays(10);
        var endDate = startDate.AddDays(1);
        var request = new CreateEventRequest(
            "DateTimeOffset Event",
            "Testing DateTimeOffset",
            startDate,
            endDate,
            "Test Location",
            new List<TicketTypeInput>
            {
            new TicketTypeInput("Standard", 100, 50)
            });

        // Act
        var response = await Client.PostWithIdempotencyAsync(
            "/api/events",
            JsonContent.Create(request),
            userId: organizerId.ToString(),
            roles: Roles.Organizer);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var eventId = await response.Content.ReadFromJsonAsync<Guid>();
        eventId.Should().NotBeEmpty();

        var getResponse = await Client.GetAsync($"/api/events/{eventId}");
        getResponse.EnsureSuccessStatusCode();
        var eventDto = await getResponse.Content.ReadFromJsonAsync<EventDetailDto>();
        eventDto!.StartDate.Should().BeCloseTo(startDate, TimeSpan.FromMilliseconds(1));
        eventDto.EndDate.Should().BeCloseTo(endDate, TimeSpan.FromMilliseconds(1));
    }
    [Fact]
    public async Task DeleteEvent_ShouldInvalidateCacheAndReturn404AfterOutboxProcessing()
    {
        // Arrange
        var organizerId = Guid.NewGuid();
        var eventId = await ExecuteDbContextAsync(async db =>
        {
            var ev = new EventBuilder(TimeProvider)
                .WithOrganizer(organizerId)
                .WithTitle("Event to Delete")
                .WithTicketType(tt => tt.WithQuantity(10))
                .Build();
            db.Events.Add(ev);
            await db.SaveChangesAsync();
            return ev.Id;
        });

        // Прогреваем кэш
        var getResponse = await Client.GetAsync($"/api/events/{eventId}");
        getResponse.EnsureSuccessStatusCode();

        // Удаляем мероприятие
        var deleteResponse = await Client.DeleteWithIdempotencyAsync(
            $"/api/events/{eventId}",
            userId: organizerId.ToString(),
            roles: Roles.Organizer);
        deleteResponse.EnsureSuccessStatusCode();

        // Запускаем обработчик Outbox вручную для синхронной инвалидации кэша
        using (var scope = Factory.Services.CreateScope())
        {
            var outboxJob = scope.ServiceProvider.GetRequiredService<OutboxProcessorJob>();
            await outboxJob.ProcessAsync(CancellationToken.None);
        }

        // Повторный GET должен вернуть 404
        var getAfterDelete = await Client.GetAsync($"/api/events/{eventId}");
        getAfterDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}