using Xunit;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using System;
using System.Linq;
using System.Reflection;

namespace EventTicketing.UnitTests.Domain
{
    public class BookingTests
    {
        private void SetTicketType(BookingItem item, TicketType ticketType)
        {
            var property = typeof(BookingItem).GetProperty(nameof(BookingItem.TicketType), BindingFlags.Public | BindingFlags.Instance);
            if (property != null && property.CanWrite)
            {
                property.SetValue(item, ticketType);
            }
            else
            {
                // Альтернатива: использовать поле, если свойство read-only
                var field = typeof(BookingItem).GetField("<TicketType>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
                field?.SetValue(item, ticketType);
            }
        }

        [Fact]
        public void Confirm_WhenPendingAndNotExpired_ChangesStatusAndGeneratesTickets()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
            ticketType.TryReserve(2);

            var booking = new Booking(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            var item = booking.Items.First();
            SetTicketType(item, ticketType);

            // Act
            booking.Confirm();

            // Assert
            Assert.Equal(BookingStatus.Confirmed, booking.Status);
            Assert.Equal(2, booking.Tickets.Count);
            Assert.All(booking.Tickets, t => Assert.Equal(ticketType.Id, t.TicketTypeId));
            Assert.All(booking.Tickets, t => Assert.Equal(booking.Id, t.BookingId));
        }

        [Fact]
        public void Confirm_WhenExpired_ThrowsInvalidOperationException()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
            var booking = new Booking(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(-1));
            booking.AddItem(ticketType.Id, 1);
            var item = booking.Items.First();
            SetTicketType(item, ticketType);

            // Act & Assert
            Assert.Throws<InvalidOperationException>(() => booking.Confirm());
        }

        [Fact]
        public void Confirm_WhenAlreadyConfirmed_ThrowsInvalidOperationException()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
            var booking = new Booking(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 1);
            var item = booking.Items.First();
            SetTicketType(item, ticketType);
            booking.Confirm();

            // Act & Assert
            Assert.Throws<InvalidOperationException>(() => booking.Confirm());
        }

        [Fact]
        public void Cancel_WhenPending_ReturnsQuantitiesAndChangesStatus()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
            ticketType.TryReserve(2); // уменьшили до 8

            var booking = new Booking(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            var item = booking.Items.First();
            SetTicketType(item, ticketType);

            // Act
            booking.Cancel();

            // Assert
            Assert.Equal(BookingStatus.Cancelled, booking.Status);
            Assert.Equal(10, ticketType.Remaining); // места вернулись
        }

        [Fact]
        public void Cancel_WhenConfirmed_ReturnsQuantitiesAndChangesStatus()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
            ticketType.TryReserve(2);
            var booking = new Booking(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(10));
            booking.AddItem(ticketType.Id, 2);
            var item = booking.Items.First();
            SetTicketType(item, ticketType);
            booking.Confirm(); // статус Confirmed, билеты сгенерированы

            // Act
            booking.Cancel();

            // Assert
            Assert.Equal(BookingStatus.Cancelled, booking.Status);
            Assert.Equal(10, ticketType.Remaining); // места вернулись
        }

        [Fact]
        public void Expire_WhenPending_ReturnsQuantitiesAndChangesStatusToExpired()
        {
            // Arrange
            var ticketType = new TicketType("Standard", 100, 10, Guid.NewGuid());
            ticketType.TryReserve(2);
            var booking = new Booking(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(-1));
            booking.AddItem(ticketType.Id, 2);
            var item = booking.Items.First();
            SetTicketType(item, ticketType);

            // Act
            booking.Expire();

            // Assert
            Assert.Equal(BookingStatus.Expired, booking.Status);
            Assert.Equal(10, ticketType.Remaining);
        }
    }
}