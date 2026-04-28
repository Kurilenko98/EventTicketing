using EventTicketing.Domain.Common;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Events;

namespace EventTicketing.Domain.Entities
{
    public class Booking : IHasDomainEvents
    {
        private readonly List<object> _domainEvents = new();

        public Guid Id { get; private set; }
        public Guid UserId { get; private set; }
        public BookingStatus Status { get; private set; }
        public DateTimeOffset CreatedAt { get; private set; }
        public DateTimeOffset ExpiresAt { get; private set; }
        public ICollection<BookingItem> Items { get; private set; } = new List<BookingItem>();
        public ICollection<Ticket> Tickets { get; private set; } = new List<Ticket>();

        // Concurrency token managed by Fluent API (Npgsql xmin)
        public uint xmin { get; private set; }

        public IReadOnlyCollection<object> DomainEvents => _domainEvents.AsReadOnly();

        public Booking(Guid userId, TimeProvider timeProvider)
        {
            Id = Guid.NewGuid();
            UserId = userId;
            Status = BookingStatus.Pending;
            CreatedAt = timeProvider.GetUtcNow();
            ExpiresAt = CreatedAt.AddMinutes(10);
        }

        private Booking() { }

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

            _domainEvents.Add(new BookingConfirmedEvent(Id, UserId, Tickets.Select(t => t.Id).ToList()));
        }

        public void Cancel()
        {
            if (Status != BookingStatus.Pending && Status != BookingStatus.Confirmed)
                throw new InvalidOperationException($"Cannot cancel booking with status {Status}.");

            foreach (var item in Items)
            {
                if (item.TicketType == null)
                    throw new InvalidOperationException($"TicketType must be loaded for booking item {item.Id}.");
                item.TicketType.Release(item.Quantity);
            }

            if (Status == BookingStatus.Confirmed)
            {
                foreach (var ticket in Tickets)
                {
                    ticket.Refund();
                }
            }

            Status = BookingStatus.Cancelled;

            // Если нужно сообщать об отмене — добавить событие
            // _domainEvents.Add(new BookingCancelledEvent(Id, UserId));
        }

        public void Expire()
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

        public void ClearDomainEvents() => _domainEvents.Clear();

        private void GenerateTickets()
        {
            foreach (var item in Items)
            {
                for (int i = 0; i < item.Quantity; i++)
                {
                    var ticket = new Ticket(
                        ticketNumber: TicketNumberGenerator.Generate(CreatedAt),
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