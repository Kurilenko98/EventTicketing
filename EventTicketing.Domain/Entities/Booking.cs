using EventTicketing.Domain.Common;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;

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

        public Booking(Guid userId, DateTimeOffset createdAt, TimeSpan reservationDuration)
        {
            Id = Guid.NewGuid();
            UserId = userId;
            Status = BookingStatus.Pending;
            CreatedAt = createdAt;
            ExpiresAt = createdAt.Add(reservationDuration);
        }

        private Booking() { }

        public void AddItem(TicketType ticketType, int quantity)
        {
            if (ticketType == null)
                throw new ArgumentNullException(nameof(ticketType));
            if (Status != BookingStatus.Pending)
                throw new InvalidOperationException("Cannot modify a booking that is not in Pending status.");

            var item = new BookingItem(Id, ticketType, quantity);
            Items.Add(item);
        }
        internal void Cancel()
        {
            if (Status != BookingStatus.Pending && Status != BookingStatus.Confirmed)
                throw new InvalidOperationException($"Cannot cancel booking with status {Status}.");

            if (Status == BookingStatus.Confirmed)
            {
                foreach (var ticket in Tickets)
                    ticket.Refund();
            }

            // Освобождение билетов выполняется доменным сервисом BookingCancellationService
            AddDomainEvent(new BookingCancelledEvent(
                Id,
                Items.Select(i => new BookingItemInfo(i.TicketTypeId, i.Quantity)).ToList().AsReadOnly()));

            Status = BookingStatus.Cancelled;
        }

        /// <summary>
        /// Marks the booking as expired.
        /// Requires <see cref="Items"/> with <see cref="BookingItem.TicketType"/> to be loaded.
        /// </summary>
        /// <param name="now">Current time.</param>
        /// <returns>Identifiers of events whose capacity was affected.</returns>
        internal IReadOnlySet<Guid> Expire(DateTimeOffset now)
        {
            if (Status != BookingStatus.Pending)
                throw new InvalidOperationException($"Cannot expire booking with status {Status}.");
            if (now < ExpiresAt)
                throw new InvalidOperationException("Booking has not yet expired.");

            Status = BookingStatus.Expired;

            var affectedEventIds = Items
                .Where(i => i.TicketType is not null)
                .Select(i => i.TicketType!.EventId)
                .ToHashSet();

            var itemsInfo = Items
                .Select(i => new BookingItemInfo(i.TicketTypeId, i.Quantity))
                .ToList();

            AddDomainEvent(new BookingExpiredEvent(Id, itemsInfo, affectedEventIds));

            return affectedEventIds;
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
            AddDomainEvent(new BookingConfirmedEvent(Id, UserId, Tickets.Select(t => t.Id).ToList().AsReadOnly()));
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
        public void EnsureCanBeManagedBy(Guid userId, bool isAdmin)
        {
            if (UserId != userId && !isAdmin)
                throw new UnauthorizedDomainException("You do not have permission to manage this booking.");
        }
    }


        public class BookingItem : BaseEntity
        {
            public Guid Id { get; private set; }
            public Guid BookingId { get; private set; }
            public Booking Booking { get; private set; } = null!;
            public Guid TicketTypeId { get; private set; }
            public int Quantity { get; private set; }
            public decimal PriceAtBooking { get; private set; }
            public string TicketTypeNameAtBooking { get; private set; } = null!;
            public TicketType? TicketType { get; private set; }

            private BookingItem() { }

            public BookingItem(Guid bookingId, TicketType ticketType, int quantity)
            {
                ArgumentNullException.ThrowIfNull(ticketType);
                if (quantity <= 0) throw new ArgumentException("Quantity must be positive.");

                Id = Guid.NewGuid();
                BookingId = bookingId;
                TicketTypeId = ticketType.Id;
                TicketType = ticketType;
                Quantity = quantity;
                PriceAtBooking = ticketType.Price;
                TicketTypeNameAtBooking = ticketType.Name;
            }
        }
    }