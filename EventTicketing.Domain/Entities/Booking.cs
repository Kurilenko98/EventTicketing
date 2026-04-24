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

        public Booking(Guid userId, DateTime expiresAt, DateTime createdAt)
        {
            Id = Guid.NewGuid();
            UserId = userId;
            Status = BookingStatus.Pending;
            CreatedAt = createdAt;
            ExpiresAt = expiresAt;
        }


        // Методы будут добавлены позже (Confirm, Cancel)
        private Booking() { }

        public ICollection<Ticket> Tickets { get; private set; } = new List<Ticket>();

        public void AddItem(Guid ticketTypeId, int quantity)
        {
            if (quantity <= 0)
                throw new ArgumentException("Quantity must be positive.");
            Items.Add(new BookingItem(ticketTypeId, quantity));
        }

        public void Confirm(TimeProvider timeProvider)
        {
            if (Status != BookingStatus.Pending)
                throw new InvalidOperationException($"Cannot confirm booking with status {Status}.");
            if (timeProvider.GetUtcNow() > ExpiresAt)
                throw new InvalidOperationException("Booking has expired.");

            Status = BookingStatus.Confirmed;
            GenerateTickets();
        }


        public void Cancel(TimeProvider timeProvider)  // добавил параметр для единообразия, внутри не используется, но может пригодиться
        {
            if (Status != BookingStatus.Pending && Status != BookingStatus.Confirmed)
                throw new InvalidOperationException($"Cannot cancel booking with status {Status}.");

            foreach (var item in Items)
            {
                if (item.TicketType == null)
                    throw new InvalidOperationException($"TicketType must be loaded for booking item {item.Id}.");
                item.TicketType.Release(item.Quantity);
            }

            Status = BookingStatus.Cancelled;
        }

        public void Expire(TimeProvider timeProvider)  // теперь принимает провайдер, хотя проверка не требуется, но для симметрии
        {
            if (Status != BookingStatus.Pending)
                throw new InvalidOperationException($"Cannot expire booking with status {Status}.");

            foreach (var item in Items)
            {
                if (item.TicketType == null)
                    throw new InvalidOperationException($"TicketType must be loaded for booking item {item.Id}.");
                item.TicketType.Release(item.Quantity);
            }

            Status = BookingStatus.Expired;
        }


        private void GenerateTickets()
        {
            foreach (var item in Items)
            {
                for (int i = 0; i < item.Quantity; i++)
                {
                    var ticket = new Ticket(
                        ticketNumber: Guid.NewGuid().ToString("N"),
                        bookingId: Id,
                        ticketTypeId: item.TicketTypeId
                    );
                    Tickets.Add(ticket);
                }
            }
        }
    }

    public class BookingItem
    {
        public Guid Id { get; private set; }
        public Guid BookingId { get; private set; }
        public Booking Booking { get; private set; }
        public Guid TicketTypeId { get; private set; }
        public TicketType TicketType { get; internal set; }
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