using EventTicketing.Domain.Common;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Events;

namespace EventTicketing.Domain.Entities
{
    public class Booking : BaseEntity
    {
        public Guid Id { get; private set; }
        public Guid UserId { get; private set; }
        public BookingStatus Status { get; private set; }
        public DateTimeOffset CreatedAt { get; private set; }
        public DateTimeOffset ExpiresAt { get; private set; }
        public ICollection<BookingItem> Items { get; private set; } = new List<BookingItem>();
        public ICollection<Ticket> Tickets { get; private set; } = new List<Ticket>();

        public Booking(Guid userId, DateTimeOffset createdAt)
        {
            Id = Guid.NewGuid();
            UserId = userId;
            Status = BookingStatus.Pending;
            CreatedAt = createdAt;
            ExpiresAt = createdAt.AddMinutes(10);
        }

        private Booking() { }

        public void AddItem(Guid ticketTypeId, int quantity)
        {
            if (quantity <= 0)
                throw new ArgumentException("Quantity must be positive.");
            Items.Add(new BookingItem(ticketTypeId, quantity));
        }


        public void Cancel()
        {
            if (Status != BookingStatus.Pending && Status != BookingStatus.Confirmed)
                throw new InvalidOperationException($"Cannot cancel booking with status {Status}.");

            if (Status == BookingStatus.Confirmed)
            {
                foreach (var ticket in Tickets)
                    ticket.Refund();
            }

            AddDomainEvent(new BookingCancelledEvent(Id,
                Items.Select(i => new BookingItemInfo(i.TicketTypeId, i.Quantity)).ToList()));
            Status = BookingStatus.Cancelled;
        }

        public void Expire(DateTimeOffset now, HashSet<Guid> affectedEventIds)

        {
            if (Status != BookingStatus.Pending)
                throw new InvalidOperationException($"Cannot expire booking with status {Status}.");
            if (now < ExpiresAt)
                throw new InvalidOperationException("Booking has not yet expired.");

            Status = BookingStatus.Expired;
            var itemsInfo = Items.Select(i => new BookingItemInfo(i.TicketTypeId, i.Quantity)).ToList();
            AddDomainEvent(new BookingExpiredEvent(Id, itemsInfo, affectedEventIds));
        }

        public void Confirm(DateTimeOffset confirmedAt, IReadOnlyList<string> ticketNumbers)
        {
            if (Status != BookingStatus.Pending)
                throw new InvalidOperationException($"Cannot confirm booking with status {Status}.");
            if (confirmedAt > ExpiresAt)
                throw new InvalidOperationException("Booking has expired.");

            int expectedCount = Items.Sum(i => i.Quantity);
            if (ticketNumbers.Count != expectedCount)
                throw new ArgumentException(
                    $"Expected {expectedCount} ticket numbers but received {ticketNumbers.Count}.");

            Status = BookingStatus.Confirmed;
            GenerateTickets(ticketNumbers);
            AddDomainEvent(new BookingConfirmedEvent(Id, UserId, Tickets.Select(t => t.Id).ToList()));
        }

        private void GenerateTickets(IReadOnlyList<string> ticketNumbers)
        {
            int index = 0;
            foreach (var item in Items)
            {
                for (int i = 0; i < item.Quantity; i++)
                {
                    Tickets.Add(new Ticket(ticketNumbers[index++], Id, item.TicketTypeId));
                }
            }
        }
    }

    public class BookingItem : BaseEntity
    {
        public Guid Id { get; private set; }
        public Guid BookingId { get; private set; }
        public Booking Booking { get; private set; } = null!;
        public Guid TicketTypeId { get; private set; }
        public TicketType? TicketType { get; private set; }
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