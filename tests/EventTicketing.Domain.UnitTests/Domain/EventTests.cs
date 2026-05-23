using Xunit;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Common;
using EventTicketing.Domain.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;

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
        var typeToRemove = new TicketType("Standard", 100, 10, ev.Id);
        ev.TicketTypes.Add(typeToRemove);

        // Пытаемся обновить список – оставляем пустой (удаляем Standard, не добавляя новых)
        var inputs = new List<TicketTypeInfo>(); // пустой список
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
        var existing = new TicketType("Standard", 100, 10, ev.Id);
        ev.TicketTypes.Add(existing);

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
}