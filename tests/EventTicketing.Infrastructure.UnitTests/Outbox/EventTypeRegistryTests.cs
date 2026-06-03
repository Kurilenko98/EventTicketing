using EventTicketing.Domain.Events;
using EventTicketing.Infrastructure.Outbox;
using FluentAssertions;
using System.Text.Json;
using Xunit;

namespace EventTicketing.Infrastructure.UnitTests.Outbox;

public class EventTypeRegistryTests
{
    private readonly EventTypeRegistry _registry;

    public EventTypeRegistryTests()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
        _registry = new EventTypeRegistry(options, Enumerable.Empty<IEventMigrator>());
    }

    [Theory]
    [InlineData(typeof(BookingConfirmedEvent), "BookingConfirmed")]
    [InlineData(typeof(BookingCancelledEvent), "BookingCancelled")]
    [InlineData(typeof(BookingExpiredEvent), "BookingExpired")]
    [InlineData(typeof(EventCapacityChangedEvent), "EventCapacityChanged")]
    [InlineData(typeof(EventCreatedEvent), "EventCreated")]
    [InlineData(typeof(EventUpdatedEvent), "EventUpdated")]
    [InlineData(typeof(EventDeletedEvent), "EventDeleted")]
    public void AllKnownDomainEvents_ShouldHaveCorrectKey(Type domainEventType, string expectedKey)
    {
        var key = _registry.GetKey(domainEventType);
        key.Should().Be(expectedKey);
    }

    [Fact]
    public void GetKey_WithUnknownType_ShouldThrowKeyNotFoundException()
    {
        Action act = () => _registry.GetKey(typeof(string));
        act.Should().Throw<KeyNotFoundException>()
           .WithMessage("*is not registered or missing [OutboxEventKey]*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Deserialize_WithInvalidPayload_ShouldThrowArgumentException(string? invalidJson)
    {
        Action act = () => _registry.Deserialize("BookingConfirmed", invalidJson!);
        act.Should().Throw<ArgumentException>()
           .WithMessage("*JSON payload cannot be null or whitespace*");
    }
}