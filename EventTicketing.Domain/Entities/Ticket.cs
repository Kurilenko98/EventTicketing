using EventTicketing.Domain.Common;
using EventTicketing.Domain.Enums;

namespace EventTicketing.Domain.Entities
{
    /// <summary>
    /// Represents a single ticket generated after a booking is confirmed.
    /// </summary>
    public class Ticket : BaseEntity
    {
        /// <summary>
        /// Unique identifier of the ticket.
        /// </summary>
        public Guid Id { get; private set; }

        /// <summary>
        /// The unique ticket number (human-readable).
        /// </summary>
        public string TicketNumber { get; private set; } = null!;

        /// <summary>
        /// The parent booking identifier.
        /// </summary>
        public Guid BookingId { get; private set; }

        /// <summary>
        /// Navigation property to the parent booking.
        /// </summary>
        public Booking Booking { get; private set; } = null!;

        /// <summary>
        /// The ticket type this ticket belongs to.
        /// </summary>
        public Guid TicketTypeId { get; private set; }

        /// <summary>
        /// Navigation property to the ticket type.
        /// </summary>
        public TicketType TicketType { get; private set; } = null!;

        /// <summary>
        /// Current status of the ticket.
        /// </summary>
        public TicketStatus Status { get; private set; }

        /// <summary>
        /// Creates a new active ticket with the given number.
        /// </summary>
        /// <param name="ticketNumber">The unique ticket number.</param>
        /// <param name="bookingId">The parent booking identifier.</param>
        /// <param name="ticketTypeId">The ticket type identifier.</param>
        public Ticket(string ticketNumber, Guid bookingId, Guid ticketTypeId)
        {
            Id = Guid.NewGuid();
            TicketNumber = ticketNumber;
            BookingId = bookingId;
            TicketTypeId = ticketTypeId;
            Status = TicketStatus.Active;
        }

        /// <summary>
        /// Parameterless constructor for EF Core materialization.
        /// </summary>
        private Ticket() { }

        /// <summary>
        /// Refunds this ticket, changing its status to <see cref="TicketStatus.Refunded"/>.
        /// Only active tickets can be refunded.
        /// </summary>
        internal void Refund()
        {
            if (Status != TicketStatus.Active)
                throw new InvalidOperationException("Only active tickets can be refunded.");
            Status = TicketStatus.Refunded;
        }
    }
}