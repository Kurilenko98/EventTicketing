using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.IntegrationTests.Builders;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Xunit;
using EventTicketing.Domain.Constants;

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
            new List<TicketTypeUpdateInput>
            {
                new TicketTypeUpdateInput(ticketType.Id, "VIP", 200, 5)
            });

        using var updateRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/events/{ev.Id}")
        {
            Content = JsonContent.Create(updateCommand)
        };
        updateRequest.Headers.Add("X-User-Id", organizerId.ToString());
        updateRequest.Headers.Add("X-Roles", Roles.Organizer);

        var updateResponse = await Client.SendAsync(updateRequest);
        if (!updateResponse.IsSuccessStatusCode)
        {
            var errorContent = await updateResponse.Content.ReadAsStringAsync();
            throw new Exception($"Update failed with status {updateResponse.StatusCode}: {errorContent}");
        }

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
}