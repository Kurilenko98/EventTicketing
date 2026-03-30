using Xunit;
using EventTicketing.Domain.Entities;
using System;

namespace EventTicketing.UnitTests.Domain
{
    public class TicketTypeTests
    {
        [Fact]
        public void TryReserve_WithSufficientQuantity_ReturnsTrueAndDecreasesRemaining()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());

            // Act
            var result = ticketType.TryReserve(3);

            // Assert
            Assert.True(result);
            Assert.Equal(7, ticketType.Remaining);
        }

        [Fact]
        public void TryReserve_WithInsufficientQuantity_ReturnsFalseAndRemainingUnchanged()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());

            // Act
            var result = ticketType.TryReserve(11);

            // Assert
            Assert.False(result);
            Assert.Equal(10, ticketType.Remaining);
        }

        [Fact]
        public void TryReserve_WithZeroQuantity_ThrowsArgumentException()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());

            // Act & Assert
            Assert.Throws<ArgumentException>(() => ticketType.TryReserve(0));
        }

        [Fact]
        public void Release_WithValidQuantity_ReturnsRemainingIncreased()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
            ticketType.TryReserve(3); // осталось 7

            // Act
            ticketType.Release(2);

            // Assert
            Assert.Equal(9, ticketType.Remaining);
        }

        [Fact]
        public void Release_WithQuantityExceedingOriginal_ThrowsInvalidOperationException()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
            ticketType.TryReserve(3); // осталось 7, можно вернуть максимум 3

            // Act & Assert
            Assert.Throws<InvalidOperationException>(() => ticketType.Release(4));
        }
    }
}