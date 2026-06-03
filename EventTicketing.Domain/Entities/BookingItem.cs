// EventTicketing.Domain/Entities/BookingItem.cs
using EventTicketing.Domain.Common;

namespace EventTicketing.Domain.Entities
{
    public class BookingItem : BaseEntity
    {
        public Guid Id { get; private set; }
        public Guid BookingId { get; private set; }
        public Booking Booking { get; private set; } = null!;
        public Guid TicketTypeId { get; private set; }
        public int Quantity { get; private set; }
        public decimal PriceAtBooking { get; private set; }
        public string TicketTypeNameAtBooking { get; private set; } = null!;
        public Guid EventId { get; private set; }           // ← новое поле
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
            EventId = ticketType.EventId;                   // ← фиксируем
        }
    }
}