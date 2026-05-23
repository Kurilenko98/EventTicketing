using EventTicketing.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class IdempotencyTransactionTests : IntegrationTestBase
{
    public IdempotencyTransactionTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task WhenHandlerFails_IdempotencyKeyIsRolledBack()
    {
        // Arrange – команда с заведомо несуществующим EventId вызовет EntityNotFoundException
        var idempotencyKey = Guid.NewGuid().ToString();
        var payload = new
        {
            EventId = Guid.NewGuid(),          // нет в БД
            TicketTypeId = Guid.NewGuid(),
            Quantity = 1
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        request.Headers.Add("X-User-Id", Guid.NewGuid().ToString());

        // Act
        var response = await Client.SendAsync(request);

        // Assert – запрос должен упасть
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Ключ идемпотентности должен отсутствовать (транзакция откатила INSERT)
        await ExecuteDbContextAsync(async db =>
        {
            var exists = await db.IdempotentRequests
                .AnyAsync(r => r.Key == idempotencyKey);
            exists.Should().BeFalse();
        });
    }
}