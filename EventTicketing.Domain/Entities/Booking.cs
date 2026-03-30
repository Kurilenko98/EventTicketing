using System;
using System.Collections.Generic;
using EventTicketing.Domain.Enums;

namespace EventTicketing.Domain.Entities
{
    public class Booking
    {
        public Guid Id { get; private set; }
        public Guid UserId { get; private set; }
        public BookingStatus Status { get; private set; }
        public DateTime CreatedAt { get; private set; }
        public DateTime ExpiresAt { get; private set; }  // для Pending броней
        public ICollection<BookingItem> Items { get; private set; } = new List<BookingItem>();

        public Booking(Guid userId, DateTime expiresAt)
        {
            Id = Guid.NewGuid();
            UserId = userId;
            Status = BookingStatus.Pending;
            CreatedAt = DateTime.UtcNow;
            ExpiresAt = expiresAt;
        }

        // Методы будут добавлены позже (Confirm, Cancel)
        private Booking() { }
    }

    public class BookingItem
    {
        public Guid Id { get; private set; }
        public Guid BookingId { get; private set; }
        public Booking Booking { get; private set; }
        public Guid TicketTypeId { get; private set; }
        public TicketType TicketType { get; private set; }
        public int Quantity { get; private set; }

        public BookingItem(Guid ticketTypeId, int quantity)
        {
            Id = Guid.NewGuid();
            TicketTypeId = ticketTypeId;
            Quantity = quantity;
        }

        private BookingItem() { }
    }
}