using EventTicketing.Domain.Common;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using FluentAssertions;

namespace EventTicketing.Domain.UnitTests;

public class EventTests
{
    private Event CreateEvent()
    {
        return new Event(
            "Test Event",
            "Description",
            DateTimeOffset.UtcNow.AddDays(1),
            DateTimeOffset.UtcNow.AddDays(2),
            "Location",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);
    }

    [Fact]
    public void UpdateTicketTypes_RemovingUnbookedType_Succeeds()
    {
        var ev = CreateEvent();
        ev.AddTicketType("Standard", 100, 10);

        // Пытаемся обновить список – оставляем пустой (удаляем Standard, не добавляя новых)
        var inputs = new List<TicketTypeInfo>();
        ev.UpdateTicketTypes(inputs);

        Assert.Empty(ev.TicketTypes);
    }

    [Fact]
    public void UpdateTicketTypes_AddingNewType_Succeeds()
    {
        var ev = CreateEvent();
        // Изначально пусто
        var inputs = new List<TicketTypeInfo>
        {
            new TicketTypeInfo(null, "VIP", 200, 5)
        };

        ev.UpdateTicketTypes(inputs);

        Assert.Single(ev.TicketTypes);
        var added = ev.TicketTypes.First();
        Assert.Equal("VIP", added.Name);
        Assert.Equal(200, added.Price);
        Assert.Equal(5, added.Quantity);
    }

    [Fact]
    public void UpdateTicketTypes_UpdatingExistingType_Succeeds()
    {
        var ev = CreateEvent();
        var existing = ev.AddTicketType("Standard", 100, 10);

        var inputs = new List<TicketTypeInfo>
        {
            new TicketTypeInfo(existing.Id, "Standard Updated", 150, 20)
        };

        ev.UpdateTicketTypes(inputs);

        Assert.Single(ev.TicketTypes);
        var updated = ev.TicketTypes.First();
        Assert.Equal("Standard Updated", updated.Name);
        Assert.Equal(150, updated.Price);
        Assert.Equal(20, updated.Quantity);
    }

    [Fact]
    public void EnsureIsUpcoming_WhenEventInPast_ThrowsException()
    {
        var pastEvent = new Event(
            "Past Event", "Desc",
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1),
            "Loc", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<BusinessRuleViolationException>(() =>
            pastEvent.EnsureIsUpcoming(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void EnsureIsUpcoming_WhenEventIsUpcoming_DoesNotThrow()
    {
        var futureEvent = new Event(
            "Future Event", "Desc",
            DateTimeOffset.UtcNow.AddDays(1),
            DateTimeOffset.UtcNow.AddDays(2),
            "Loc", Guid.NewGuid(), DateTimeOffset.UtcNow);

        futureEvent.EnsureIsUpcoming(DateTimeOffset.UtcNow);
    }

    [Fact]
    public void UpdateTicketTypes_ReturnsCorrectRemovedIds()
    {
        var ev = CreateEvent();
        var type1 = ev.AddTicketType("Type1", 50, 10);
        var type2 = ev.AddTicketType("Type2", 75, 5);

        var inputs = new List<TicketTypeInfo>
        {
            new(type1.Id, "Type1 Updated", 60, 15)
        };

        var removedIds = ev.UpdateTicketTypes(inputs);

        removedIds.Should().ContainSingle().Which.Should().Be(type2.Id);
        ev.TicketTypes.Should().ContainSingle().Which.Id.Should().Be(type1.Id);
    }

    [Fact]
    public void UpdateTicketTypes_NoRemoval_ReturnsEmptyCollection()
    {
        var ev = CreateEvent();
        var type = ev.AddTicketType("Standard", 100, 10);

        var inputs = new List<TicketTypeInfo>
        {
            new(type.Id, "Standard", 100, 10)
        };

        var removedIds = ev.UpdateTicketTypes(inputs);
        removedIds.Should().BeEmpty();
    }

    [Fact]
    public void EnsureCanBeModifiedBy_OwnerOrAdmin_DoesNotThrow()
    {
        var ev = CreateEvent();
        var ownerId = ev.OrganizerId;
        ev.EnsureCanBeModifiedBy(ownerId, false);
        ev.EnsureCanBeModifiedBy(Guid.NewGuid(), true);
    }

    [Fact]
    public void EnsureCanBeModifiedBy_NonOwnerNonAdmin_ThrowsUnauthorized()
    {
        var ev = CreateEvent();
        Assert.Throws<UnauthorizedDomainException>(() => ev.EnsureCanBeModifiedBy(Guid.NewGuid(), false));
    }
    [Fact]
    public void UpdateTicketTypes_RemovingTypeWithActiveBookings_ThrowsBusinessRuleViolationException()
    {
        var ev = CreateEvent();
        var existing = ev.AddTicketType("Standard", 100, 10);
        existing.TryReserve(2); // Remaining становится 8 < 10

        var inputs = new List<TicketTypeInfo>();

        Action act = () => ev.UpdateTicketTypes(inputs);

        act.Should().Throw<BusinessRuleViolationException>()
           .WithMessage("*Cannot remove ticket type*");
    }

    [Fact]
    public void UpdateTicketTypes_ChangingPriceWithActiveBookings_ThrowsBusinessRuleViolationException()
    {
        var ev = CreateEvent();
        var existing = ev.AddTicketType("Standard", 100, 10);
        existing.TryReserve(1);

        var inputs = new List<TicketTypeInfo>
    {
        new(existing.Id, "Standard", 150, 10)
    };

        Action act = () => ev.UpdateTicketTypes(inputs);

        act.Should().Throw<BusinessRuleViolationException>()
           .WithMessage("*Cannot change price*");
    }
}