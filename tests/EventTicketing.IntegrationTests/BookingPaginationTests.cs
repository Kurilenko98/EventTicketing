using EventTicketing.Application.Common.Models;
using EventTicketing.Application.Features.Bookings.Queries;
using EventTicketing.Domain.Entities;
using EventTicketing.IntegrationTests.Builders;
using EventTicketing.IntegrationTests.Contracts;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class BookingPaginationTests : IntegrationTestBase
{
    public BookingPaginationTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task GetMyBookings_ShouldReturnCorrectPage()
    {
        var userId = Guid.NewGuid();
        Guid ticketTypeId;

        // Arrange – создаём событие и тип билета через билдер
        await ExecuteDbContextAsync(async db =>
        {
            var ev = new EventBuilder(TimeProvider)
                .WithTicketType(tt => tt.WithName("Standard").WithPrice(100).WithQuantity(20))
                .Build();
            db.Events.Add(ev);
            await db.SaveChangesAsync();

            ticketTypeId = ev.TicketTypes.First().Id;

            // Создаём 5 бронирований для пользователя
            for (int i = 0; i < 5; i++)
            {
                var booking = new BookingBuilder(TimeProvider.GetUtcNow())
                    .WithUserId(userId)
                    .AddItem(ev.TicketTypes.First(), 1)  // передаём объект TicketType
                    .Build();
                db.Bookings.Add(booking);
            }
            await db.SaveChangesAsync();
        });

        // Act
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/bookings?pageNumber=2&pageSize=2");
        request.Headers.Add("X-User-Id", userId.ToString());
        var response = await Client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var content = await response.Content.ReadFromJsonAsync<PaginatedResponse<BookingSummaryDto>>(jsonOptions);

        // Assert
        content.Should().NotBeNull();
        content!.PageNumber.Should().Be(2);
        content.TotalCount.Should().Be(5);
        content.Items.Should().HaveCount(2);
        content.HasPreviousPage.Should().BeTrue();
        content.HasNextPage.Should().BeTrue();
    }
}