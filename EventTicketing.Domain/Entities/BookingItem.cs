using EventTicketing.Domain.Common;

namespace EventTicketing.Domain.Entities
{
    /// <summary>
    /// A single line item within a booking, representing a reserved ticket type
    /// and its quantity. Immutable after creation.
    /// </summary>
    public class BookingItem : BaseEntity
    {
        /// <summary>
        /// Unique identifier of the booking item.
        /// </summary>
        public Guid Id { get; private set; }

        /// <summary>
        /// The parent booking identifier.
        /// </summary>
        public Guid BookingId { get; private set; }

        /// <summary>
        /// Navigation property to the parent booking.
        /// </summary>
        public Booking Booking { get; private set; } = null!;

        /// <summary>
        /// The ticket type being reserved.
        /// </summary>
        public Guid TicketTypeId { get; private set; }

        /// <summary>
        /// The number of tickets reserved.
        /// </summary>
        public int Quantity { get; private set; }

        /// <summary>
        /// The price at the time of booking (snapshot).
        /// </summary>
        public decimal PriceAtBooking { get; private set; }

        /// <summary>
        /// The name of the ticket type at the time of booking (snapshot).
        /// </summary>
        public string TicketTypeNameAtBooking { get; private set; } = null!;

        /// <summary>
        /// Denormalized event identifier for fast access without loading
        /// <see cref="TicketType"/>.
        /// </summary>
        public Guid EventId { get; private set; }

        /// <summary>
        /// Navigation property to the ticket type. Must be explicitly included
        /// when needed for inventory release operations.
        /// </summary>
        public TicketType? TicketType { get; private set; }

        /// <summary>
        /// Parameterless constructor for EF Core materialization.
        /// </summary>
        private BookingItem() { }

        /// <summary>
        /// Creates a new booking item with a snapshot of the ticket type's current
        /// price and name.
        /// </summary>
        /// <param name="bookingId">The parent booking identifier.</param>
        /// <param name="ticketType">The ticket type being reserved.</param>
        /// <param name="quantity">The number of tickets to reserve.</param>
        /// <exception cref="ArgumentNullException">If <paramref name="ticketType"/> is null.</exception>
        /// <exception cref="ArgumentException">If <paramref name="quantity"/> is not positive.</exception>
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
            EventId = ticketType.EventId;
        }
    }
}