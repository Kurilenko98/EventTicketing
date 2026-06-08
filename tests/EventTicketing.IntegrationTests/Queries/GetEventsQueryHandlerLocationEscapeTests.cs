using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.IntegrationTests.Builders;
using EventTicketing.IntegrationTests.Contracts;
using FluentAssertions;
using System.Net.Http.Json;

namespace EventTicketing.IntegrationTests.Queries;

public class GetEventsQueryHandlerLocationEscapeTests : IntegrationTestBase
{
    public GetEventsQueryHandlerLocationEscapeTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task GetEvents_WithPercentSign_DoesNotReturnAllEvents()
    {
        // Arrange
        var organizerId = Guid.NewGuid();

        var ev1 = new EventBuilder(TimeProvider)
            .WithTitle("Special Event")
            .WithOrganizer(organizerId)
            .WithLocation("Special%Location")
            .WithTicketType(tt => tt.WithName("VIP").WithPrice(100).WithQuantity(5))
            .Build();

        var ev2 = new EventBuilder(TimeProvider)
            .WithTitle("Regular Event")
            .WithOrganizer(organizerId)
            .WithLocation("RegularLocation")
            .WithTicketType(tt => tt.WithName("Standard").WithPrice(50).WithQuantity(10))
            .Build();

        await ExecuteDbContextAsync(async db =>
        {
            db.Events.AddRange(ev1, ev2);
            await db.SaveChangesAsync();
        });

        // Act: % кодируется как %25, чтобы сервер получил чистый символ '%'
        var response = await Client.GetAsync("/api/events?location=Special%25Location");
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadFromJsonAsync<PaginatedResponse<EventDto>>();

        // Assert
        content.Should().NotBeNull();
        content!.Items.Should().ContainSingle(e => e.Location == "Special%Location");
        content.Items.Should().NotContain(e => e.Location == "RegularLocation");
    }

    [Fact]
    public async Task GetEvents_WithUnderscore_DoesNotMatchAll()
    {
        // Arrange
        var organizerId = Guid.NewGuid();

        var ev1 = new EventBuilder(TimeProvider)
            .WithTitle("Underscore Event")
            .WithOrganizer(organizerId)
            .WithLocation("Under_score")
            .WithTicketType(tt => tt.WithName("VIP").WithPrice(100).WithQuantity(5))
            .Build();

        var ev2 = new EventBuilder(TimeProvider)
            .WithTitle("Regular Event")
            .WithOrganizer(organizerId)
            .WithLocation("Underscore")
            .WithTicketType(tt => tt.WithName("Standard").WithPrice(50).WithQuantity(10))
            .Build();

        await ExecuteDbContextAsync(async db =>
        {
            db.Events.AddRange(ev1, ev2);
            await db.SaveChangesAsync();
        });

        // Act: клиент передаёт неэкранированный символ '_'. Хэндлер сам его изолирует.
        var response = await Client.GetAsync("/api/events?location=Under_score");
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadFromJsonAsync<PaginatedResponse<EventDto>>();

        // Assert
        content.Should().NotBeNull();
        content!.Items.Should().ContainSingle(e => e.Location == "Under_score");
        content.Items.Should().NotContain(e => e.Location == "Underscore");
    }
}