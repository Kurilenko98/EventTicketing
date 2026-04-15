using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class CachingTests : IntegrationTestBase
{
    public CachingTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task EventDetailsCache_InvalidatesOnUpdate()
    {
        // Arrange
        var organizerId = Guid.NewGuid();

        var ev = new Event("Cached Event", "Desc", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(2), "Loc", organizerId);
        var ticketType = new TicketType("Standard", 100, 10, ev.Id);
        ev.TicketTypes.Add(ticketType);

        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Events.Add(ev);
            await db.SaveChangesAsync();
        }

        // Первый запрос — должен закэшироваться
        var response1 = await Client.GetAsync($"/api/events/{ev.Id}");
        response1.EnsureSuccessStatusCode();
        var event1 = await response1.Content.ReadFromJsonAsync<EventDetailDto>();
        event1!.Title.Should().Be("Cached Event");

        // Второй запрос — должен вернуться из кэша
        var response2 = await Client.GetAsync($"/api/events/{ev.Id}");
        var event2 = await response2.Content.ReadFromJsonAsync<EventDetailDto>();
        event2!.Title.Should().Be("Cached Event");

        // Обновляем мероприятие через API
        var updateCommand = new UpdateEventCommand(
            ev.Id,
            "Updated Title",
            ev.Description,
            ev.StartDate,
            ev.EndDate,
            ev.Location,
            new List<TicketTypeUpdateInput>
            {
            new TicketTypeUpdateInput(ticketType.Id, "VIP", 200, 5)
            });

        using var updateRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/events/{ev.Id}")
        {
            Content = JsonContent.Create(updateCommand)
        };
        updateRequest.Headers.Add("X-User-Id", organizerId.ToString());
        updateRequest.Headers.Add("X-Roles", "Organizer");

        var updateResponse = await Client.SendAsync(updateRequest);
        if (!updateResponse.IsSuccessStatusCode)
        {
            var errorContent = await updateResponse.Content.ReadAsStringAsync();
            throw new Exception($"Update failed with status {updateResponse.StatusCode}: {errorContent}");
        }


        // Для отладки можно раскомментировать
        // var errorContent = await updateResponse.Content.ReadAsStringAsync();
        // updateResponse.EnsureSuccessStatusCode();

        updateResponse.EnsureSuccessStatusCode();

        // Третий запрос — должен вернуть обновлённые данные (кэш сброшен)
        var response3 = await Client.GetAsync($"/api/events/{ev.Id}");
        var event3 = await response3.Content.ReadFromJsonAsync<EventDetailDto>();
        event3!.Title.Should().Be("Updated Title");
    }

    [Fact]
    public async Task GetEvents_WithInvalidPagination_ReturnsBadRequest()
    {
        // Act
        var response = await Client.GetAsync("/api/events?pageNumber=0&pageSize=10");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Page number must be greater than or equal to 1.");
    }
}