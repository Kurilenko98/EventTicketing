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

        private readonly List<BookingItem> _items = new();
        private readonly List<Ticket> _tickets = new();

        public IReadOnlyCollection<BookingItem> Items => _items.AsReadOnly();
        public IReadOnlyCollection<Ticket> Tickets => _tickets.AsReadOnly();
        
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
            _items.Add(item);
        }

        internal void Cancel()
        {
            if (Status != BookingStatus.Pending && Status != BookingStatus.Confirmed)
                throw new InvalidOperationException($"Cannot cancel booking with status {Status}.");

            if (Status == BookingStatus.Confirmed)
            {
                foreach (var ticket in _tickets)
                    ticket.Refund();
            }

            var itemsInfo = new List<BookingItemInfo>(_items.Count);
            foreach (var item in _items)
            {
                itemsInfo.Add(new BookingItemInfo(item.TicketTypeId, item.Quantity));
            }

            AddDomainEvent(new BookingCancelledEvent(Id, itemsInfo.AsReadOnly()));
            Status = BookingStatus.Cancelled;
        }

        internal void Expire(DateTimeOffset now)
        {
            if (Status != BookingStatus.Pending)
                throw new InvalidOperationException($"Cannot expire booking with status {Status}.");
            if (now < ExpiresAt)
                throw new InvalidOperationException("Booking has not yet expired.");

            Status = BookingStatus.Expired;

            // Однопроходной сбор данных с предвыделенной ёмкостью
            var affectedEventIds = new HashSet<Guid>(_items.Count);
            var itemsInfo = new List<BookingItemInfo>(_items.Count);

            foreach (var item in _items)
            {
                affectedEventIds.Add(item.EventId);       // автономно, без TicketType
                itemsInfo.Add(new BookingItemInfo(item.TicketTypeId, item.Quantity));
            }

            AddDomainEvent(new BookingExpiredEvent(Id, itemsInfo, affectedEventIds));
        }

        public void Confirm(DateTimeOffset confirmedAt, IReadOnlyList<string> ticketNumbers)
        {
            ArgumentNullException.ThrowIfNull(ticketNumbers);

            if (Status != BookingStatus.Pending)
            {
                throw new BusinessRuleViolationException("Only pending bookings can be confirmed.");
            }

            if (confirmedAt > ExpiresAt)
            {
                throw new BusinessRuleViolationException("The booking has expired and cannot be confirmed.");
            }

            int expectedCount = _items.Sum(i => i.Quantity);
            if (ticketNumbers.Count != expectedCount)
            {
                // Переведено на BusinessRuleViolationException, чтобы возвращать 400 BadRequest, а не ложный 500 Internal Server Error
                throw new BusinessRuleViolationException(
                    $"Ticket numbers count mismatch. Expected {expectedCount} ticket numbers but received {ticketNumbers.Count}.");
            }

            Status = BookingStatus.Confirmed;
            GenerateTickets(ticketNumbers);

            AddDomainEvent(new BookingConfirmedEvent(
                Id,
                UserId,
                _tickets.Select(t => t.Id).ToList().AsReadOnly()));
        }

        private void GenerateTickets(IReadOnlyList<string> ticketNumbers)
        {
            int index = 0;
            foreach (var item in _items)
            {
                for (int i = 0; i < item.Quantity; i++)
                {
                    _tickets.Add(new Ticket(ticketNumbers[index++], Id, item.TicketTypeId));
                }
            }
        }

        public void EnsureCanBeManagedBy(Guid userId, bool isAdmin)
        {
            if (UserId != userId && !isAdmin)
                throw new UnauthorizedDomainException("You do not have permission to manage this booking.");
        }
    }
}