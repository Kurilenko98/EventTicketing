using EventTicketing.Application.Features.Events.Commands;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Domain.Constants;
using EventTicketing.Infrastructure.Persistence; // Подставь твой корректный namespace для AppDbContext
using EventTicketing.Presentation.Models.Requests;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace EventTicketing.IntegrationTests.Scenarios;

public class EventConcurrencyTests : IntegrationTestBase
{
    private readonly CustomWebApplicationFactory _factory;

    public EventConcurrencyTests(CustomWebApplicationFactory factory) : base(factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task UpdateEvent_WithParallelTicketTypeChanges_ShouldRetryOnConcurrencyAndBothSucceed()
    {
        // Arrange
        var adminId = Guid.NewGuid();

        var createRequest = new CreateEventRequest(
            "Concurrency Event",
            "Testing retry",
            DateTimeOffset.UtcNow.AddDays(1),
            DateTimeOffset.UtcNow.AddDays(2),
            "Location",
            new List<TicketTypeInput> { new("VIP", 100, 50) });

        var createMessage = new HttpRequestMessage(HttpMethod.Post, "/api/Events")
        {
            Content = JsonContent.Create(createRequest)
        };
        createMessage.Headers.Add("X-User-Id", adminId.ToString());
        createMessage.Headers.Add("X-Roles", Roles.Admin);
        createMessage.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString()); // добавлено

        var createResponse = await Client.SendAsync(createMessage);
        createResponse.EnsureSuccessStatusCode();
        var eventId = await createResponse.Content.ReadFromJsonAsync<Guid>();

        // Получаем актуальные типы билетов (этот вызов прогреет кэш Redis значением 50)
        var getResponse = await Client.GetAsync($"/api/Events/{eventId}");
        getResponse.EnsureSuccessStatusCode();
        var eventDetail = await getResponse.Content.ReadFromJsonAsync<EventDetailDto>();
        var existingTicketType = eventDetail!.TicketTypes.First();

        // Два запроса на обновление, каждый меняет количество билетов.
        // Это гарантированно изменит TicketType.xmin и вызовет конфликт оптимистичной блокировки.
        var updateRequestA = new UpdateEventRequest(
            eventDetail.Title,
            eventDetail.Description,
            eventDetail.StartDate,
            eventDetail.EndDate,
            eventDetail.Location,
            new List<TicketTypeRequestInput>
            {
            new(existingTicketType.Id, existingTicketType.Name, existingTicketType.Price, 40)
            });

        var updateRequestB = new UpdateEventRequest(
            eventDetail.Title,
            eventDetail.Description,
            eventDetail.StartDate,
            eventDetail.EndDate,
            eventDetail.Location,
            new List<TicketTypeRequestInput>
            {
            new(existingTicketType.Id, existingTicketType.Name, existingTicketType.Price, 30)
            });

        var messageA = new HttpRequestMessage(HttpMethod.Put, $"/api/Events/{eventId}")
        {
            Content = JsonContent.Create(updateRequestA)
        };
        messageA.Headers.Add("X-User-Id", adminId.ToString());
        messageA.Headers.Add("X-Roles", Roles.Admin);

        var messageB = new HttpRequestMessage(HttpMethod.Put, $"/api/Events/{eventId}")
        {
            Content = JsonContent.Create(updateRequestB)
        };
        messageB.Headers.Add("X-User-Id", adminId.ToString());
        messageB.Headers.Add("X-Roles", Roles.Admin);

        messageA.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        messageB.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        // Act – параллельная отправка в Kestrel
        var taskA = Client.SendAsync(messageA);
        var taskB = Client.SendAsync(messageB);
        await Task.WhenAll(taskA, taskB);

        // Assert – оба HTTP-запроса обязаны завершиться успехом (204 NoContent) благодаря механизму retry
        (await taskA).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await taskB).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // КРИТИЧЕСКОЕ ИСПРАВЛЕНИЕ: Проверяем состояние источника правды напрямую в СУБД.
        // Это изолирует тест от логики асинхронной инвалидации распределенного кэша.
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var dbTicketType = await dbContext.TicketTypes
            .AsNoTracking() // Отключаем кэш первого уровня самого EF Core
            .FirstOrDefaultAsync(t => t.Id == existingTicketType.Id);

        dbTicketType.Should().NotBeNull();

        // Финальное значение в БД должно быть результатом победы одного из двух запросов (30 или 40),
        // но строго не первоначальные 50.
        dbTicketType!.Quantity.Should().BeOneOf(new[] { 40, 30 });
    }
}