using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using System;
using Xunit;

namespace EventTicketing.Domain.UnitTests;

public class TicketTypeTests
{
    // Существующие тесты остаются без изменений

    [Fact]
    public void TryReserve_WithSufficientQuantity_ReturnsTrueAndDecreasesRemaining()
    {
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        var result = ticketType.TryReserve(3);
        Assert.True(result);
        Assert.Equal(7, ticketType.Remaining);
    }

    [Fact]
    public void TryReserve_WithInsufficientQuantity_ReturnsFalseAndRemainingUnchanged()
    {
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        var result = ticketType.TryReserve(11);
        Assert.False(result);
        Assert.Equal(10, ticketType.Remaining);
    }

    [Fact]
    public void TryReserve_WithZeroQuantity_ThrowsArgumentException()
    {
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        Assert.Throws<ArgumentException>(() => ticketType.TryReserve(0));
    }

    [Fact]
    public void Release_WithValidQuantity_ReturnsRemainingIncreased()
    {
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        ticketType.TryReserve(3);
        ticketType.Release(2);
        Assert.Equal(9, ticketType.Remaining);
    }

    [Fact]
    public void Release_WithQuantityExceedingOriginal_ThrowsInvalidOperationException()
    {
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        ticketType.TryReserve(3);
        Assert.Throws<InvalidOperationException>(() => ticketType.Release(4));
    }


    [Fact]
    public void Update_WithValidQuantity_ChangesPropertiesAndRecalculatesRemaining()
    {
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        ticketType.TryReserve(3); // Remaining = 7

        ticketType.Update("VIP", 200, 15); // Quantity = 15, Remaining = 15 - 3 = 12

        Assert.Equal("VIP", ticketType.Name);
        Assert.Equal(200, ticketType.Price);
        Assert.Equal(15, ticketType.Quantity);
        Assert.Equal(12, ticketType.Remaining);
    }

    [Fact]
    public void Update_WhenNewQuantityBelowReserved_ThrowsBusinessRuleViolation()
    {
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        ticketType.TryReserve(3); // зарезервировано 3, осталось 7

        // Пытаемся уменьшить общее количество до 2 (ниже уже зарезервированных 3)
        Assert.Throws<BusinessRuleViolationException>(() => ticketType.Update("VIP", 200, 2));
    }

    [Fact]
    public void Update_WithInvalidName_ThrowsArgumentException()
    {
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        Assert.Throws<ArgumentException>(() => ticketType.Update("", 200, 15));
        Assert.Throws<ArgumentException>(() => ticketType.Update("   ", 200, 15));
    }

    [Fact]
    public void Update_WithInvalidPrice_ThrowsArgumentException()
    {
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        Assert.Throws<ArgumentException>(() => ticketType.Update("VIP", 0, 15));
        Assert.Throws<ArgumentException>(() => ticketType.Update("VIP", -10, 15));
    }

    [Fact]
    public void Update_WithInvalidQuantity_ThrowsArgumentException()
    {
        var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
        Assert.Throws<ArgumentException>(() => ticketType.Update("VIP", 200, 0));
        Assert.Throws<ArgumentException>(() => ticketType.Update("VIP", 200, -5));
    }
}