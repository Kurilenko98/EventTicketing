using Xunit;
using EventTicketing.Domain.Entities;
using System;

namespace EventTicketing.Domain.UnitTests;

public class TicketTypeTests
{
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
}