using EventTicketing.Domain.Events;
using EventTicketing.Infrastructure.Outbox;
using FluentAssertions;
using Xunit;

namespace EventTicketing.Infrastructure.UnitTests.Outbox;

public class EventTypeRegistryTests
{
    [Theory]
    [InlineData(typeof(BookingConfirmedEvent))]
    [InlineData(typeof(BookingCancelledEvent))]
    [InlineData(typeof(BookingExpiredEvent))]
    [InlineData(typeof(EventCapacityChangedEvent))]
    [InlineData(typeof(EventCreatedEvent))]
    [InlineData(typeof(EventUpdatedEvent))]
    [InlineData(typeof(EventDeletedEvent))]
    public void AllKnownDomainEvents_ShouldBeRegisteredCorrectlyByConvention(Type domainEventType)
    {
        var key = EventTypeRegistry.GetKey(domainEventType);

        key.Should().NotBeNullOrEmpty();
        key.Should().Be(domainEventType.Name.EndsWith("Event") ? domainEventType.Name[..^5] : domainEventType.Name);
    }

    [Fact]
    public void GetKey_WithUnknownType_ShouldThrowKeyNotFoundException()
    {
        Action act = () => EventTypeRegistry.GetKey(typeof(string));
        act.Should().Throw<KeyNotFoundException>().WithMessage("*is not registered*");
    }
}