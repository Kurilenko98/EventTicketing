using EventTicketing.Domain.Common;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;

namespace EventTicketing.Domain.Entities
{
    /// <summary>
    /// Represents a booking (reservation) of one or more ticket types.
    /// Root aggregate of the booking lifecycle bounded context.
    /// </summary>
    public class Booking : BaseEntity
    {
        /// <summary>
        /// Unique identifier of the booking.
        /// </summary>
        public Guid Id { get; private set; }

        /// <summary>
        /// The user who owns this booking.
        /// </summary>
        public Guid UserId { get; private set; }

        /// <summary>
        /// Current status of the booking.
        /// </summary>
        public BookingStatus Status { get; private set; }

        /// <summary>
        /// Timestamp when the booking was created.
        /// </summary>
        public DateTimeOffset CreatedAt { get; private set; }

        /// <summary>
        /// Timestamp after which the booking expires if not confirmed.
        /// </summary>
        public DateTimeOffset ExpiresAt { get; private set; }

        private readonly List<BookingItem> _items = new();
        private readonly List<Ticket> _tickets = new();

        /// <summary>
        /// The line items of this booking, each representing a reserved ticket type.
        /// </summary>
        public IReadOnlyCollection<BookingItem> Items => _items.AsReadOnly();

        /// <summary>
        /// The tickets generated when the booking is confirmed.
        /// </summary>
        public IReadOnlyCollection<Ticket> Tickets => _tickets.AsReadOnly();

        /// <summary>
        /// Creates a new pending booking for the given user.
        /// </summary>
        /// <param name="userId">The owner of the booking.</param>
        /// <param name="createdAt">The creation timestamp.</param>
        /// <param name="reservationDuration">How long the reservation is valid.</param>
        public Booking(Guid userId, DateTimeOffset createdAt, TimeSpan reservationDuration)
        {
            Id = Guid.NewGuid();
            UserId = userId;
            Status = BookingStatus.Pending;
            CreatedAt = createdAt;
            ExpiresAt = createdAt.Add(reservationDuration);
        }

        /// <summary>
        /// Parameterless constructor for EF Core materialization.
        /// </summary>
        private Booking() { }

        /// <summary>
        /// Adds a line item to the booking. Only allowed when the booking is still pending.
        /// </summary>
        /// <param name="ticketType">The ticket type being reserved.</param>
        /// <param name="quantity">The number of tickets to reserve.</param>
        /// <exception cref="ArgumentNullException">If <paramref name="ticketType"/> is null.</exception>
        /// <exception cref="InvalidOperationException">If the booking is not in Pending status.</exception>
        public void AddItem(TicketType ticketType, int quantity)
        {
            if (ticketType == null)
                throw new ArgumentNullException(nameof(ticketType));
            if (Status != BookingStatus.Pending)
                throw new InvalidOperationException("Cannot modify a booking that is not in Pending status.");

            var item = new BookingItem(Id, ticketType, quantity);
            _items.Add(item);
        }

        /// <summary>
        /// Cancels the booking. Releases reserved inventory and refunds tickets
        /// if already confirmed. Raises a <see cref="BookingCancelledEvent"/>.
        /// </summary>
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

        /// <summary>
        /// Expires the booking. Only allowed when pending and the current time
        /// is past <see cref="ExpiresAt"/>. Raises a <see cref="BookingExpiredEvent"/>
        /// that includes the affected event IDs for cache invalidation.
        /// </summary>
        internal void Expire(DateTimeOffset now)
        {
            if (Status != BookingStatus.Pending)
                throw new InvalidOperationException($"Cannot expire booking with status {Status}.");
            if (now < ExpiresAt)
                throw new InvalidOperationException("Booking has not yet expired.");

            Status = BookingStatus.Expired;

            var affectedEventIds = new HashSet<Guid>(_items.Count);
            var itemsInfo = new List<BookingItemInfo>(_items.Count);

            foreach (var item in _items)
            {
                affectedEventIds.Add(item.EventId);
                itemsInfo.Add(new BookingItemInfo(item.TicketTypeId, item.Quantity));
            }

            AddDomainEvent(new BookingExpiredEvent(Id, itemsInfo, affectedEventIds));
        }

        /// <summary>
        /// Confirms the booking and generates tickets. The number of ticket
        /// numbers must exactly match the total quantity across all items.
        /// </summary>
        /// <param name="confirmedAt">The confirmation timestamp.</param>
        /// <param name="ticketNumbers">The pre-generated ticket numbers.</param>
        /// <exception cref="BusinessRuleViolationException">If the booking is not pending,
        /// has already expired, or the ticket numbers count does not match.</exception>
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

        /// <summary>
        /// Distributes ticket numbers across line items, creating a <see cref="Ticket"/>
        /// for each reserved seat.
        /// </summary>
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

        /// <summary>
        /// Verifies that the given user is either the owner of the booking or an admin.
        /// </summary>
        /// <param name="userId">The user to check.</param>
        /// <param name="isAdmin">Whether the user has the Admin role.</param>
        /// <exception cref="UnauthorizedDomainException">If the check fails.</exception>
        public void EnsureCanBeManagedBy(Guid userId, bool isAdmin)
        {
            if (UserId != userId && !isAdmin)
                throw new UnauthorizedDomainException("You do not have permission to manage this booking.");
        }
    }
}