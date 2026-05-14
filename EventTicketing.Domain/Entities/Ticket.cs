using EventTicketing.Domain.Common;
using EventTicketing.Domain.Enums;

namespace EventTicketing.Domain.Entities
{
    public class Ticket : BaseEntity
    {
        public Guid Id { get; private set; }
        public string TicketNumber { get; private set; } = null!;
        public Guid BookingId { get; private set; }
        public Booking Booking { get; private set; } = null!;
        public Guid TicketTypeId { get; private set; }
        public TicketType TicketType { get; private set; } = null!;
        public TicketStatus Status { get; private set; }

        public Ticket(string ticketNumber, Guid bookingId, Guid ticketTypeId)
        {
            Id = Guid.NewGuid();
            TicketNumber = ticketNumber;
            BookingId = bookingId;
            TicketTypeId = ticketTypeId;
            Status = TicketStatus.Active;
        }

        private Ticket() { }

        internal void Refund()
        {
            if (Status != TicketStatus.Active)
                throw new InvalidOperationException("Only active tickets can be refunded.");
            Status = TicketStatus.Refunded;
        }
    }
}