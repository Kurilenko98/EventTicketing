using EventTicketing.Domain.Common;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;

namespace EventTicketing.Domain.Entities
{
    /// <summary>
    /// Represents a category of tickets for an event with a defined price and
    /// available quantity. Manages inventory via <see cref="TryReserve"/> and
    /// <see cref="Release"/>.
    /// </summary>
    public class TicketType : BaseEntity
    {
        /// <summary>
        /// Unique identifier of the ticket type.
        /// </summary>
        public Guid Id { get; private set; }

        /// <summary>
        /// The display name of the ticket type.
        /// </summary>
        public string Name { get; private set; } = null!;

        /// <summary>
        /// The price per ticket.
        /// </summary>
        public decimal Price { get; private set; }

        /// <summary>
        /// The total quantity of tickets initially available.
        /// </summary>
        public int Quantity { get; private set; }

        /// <summary>
        /// The number of tickets still available for reservation.
        /// </summary>
        public int Remaining { get; private set; }

        /// <summary>
        /// The parent event identifier.
        /// </summary>
        public Guid EventId { get; private set; }

        /// <summary>
        /// Navigation property to the parent event.
        /// </summary>
        public Event Event { get; private set; } = null!;

        /// <summary>
        /// Creates a new ticket type with the full quantity available.
        /// </summary>
        /// <param name="name">The display name.</param>
        /// <param name="price">The price per ticket.</param>
        /// <param name="quantity">The total available quantity.</param>
        /// <param name="eventId">The parent event identifier.</param>
        public TicketType(string name, decimal price, int quantity, Guid eventId)
        {
            Id = Guid.NewGuid();
            Name = name;
            Price = price;
            Quantity = quantity;
            Remaining = quantity;
            EventId = eventId;
        }

        /// <summary>
        /// Parameterless constructor for EF Core materialization.
        /// </summary>
        private TicketType() { }

        /// <summary>
        /// Attempts to reserve the specified quantity. Returns <c>false</c> if
        /// insufficient tickets remain. On success, decrements <see cref="Remaining"/>
        /// and raises an <see cref="EventCapacityChangedEvent"/>.
        /// </summary>
        /// <param name="quantity">The number of tickets to reserve.</param>
        /// <returns><c>true</c> if the reservation succeeded; otherwise <c>false</c>.</returns>
        public bool TryReserve(int quantity)
        {
            if (quantity <= 0)
                throw new ArgumentException("Quantity must be positive.");
            if (Remaining < quantity)
                return false;
            Remaining -= quantity;
            AddDomainEvent(new EventCapacityChangedEvent(EventId));
            return true;
        }

        /// <summary>
        /// Releases previously reserved tickets back to the pool. Cannot exceed
        /// the original total quantity.
        /// </summary>
        /// <param name="quantity">The number of tickets to release.</param>
        public void Release(int quantity)
        {
            if (quantity <= 0)
                throw new ArgumentException("Quantity must be positive.");
            if (Remaining + quantity > Quantity)
                throw new InvalidOperationException("Cannot release more than originally available.");
            Remaining += quantity;
            AddDomainEvent(new EventCapacityChangedEvent(EventId));
        }

        /// <summary>
        /// Updates the ticket type's name, price, and total quantity. Recalculates
        /// <see cref="Remaining"/> based on the already reserved count.
        /// </summary>
        /// <param name="name">The new name.</param>
        /// <param name="price">The new price.</param>
        /// <param name="newQuantity">The new total quantity.</param>
        /// <exception cref="BusinessRuleViolationException">If the new quantity is
        /// less than the already reserved tickets.</exception>
        public void Update(string name, decimal price, int newQuantity)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Name cannot be empty", nameof(name));
            if (price <= 0)
                throw new ArgumentException("Price must be positive", nameof(price));
            if (newQuantity <= 0)
                throw new ArgumentException("Quantity must be positive", nameof(newQuantity));

            int reservedCount = Quantity - Remaining;
            if (newQuantity < reservedCount)
                throw new BusinessRuleViolationException(
                    $"Cannot reduce total quantity to {newQuantity}. {reservedCount} tickets are already reserved.");

            Name = name;
            Price = price;
            Quantity = newQuantity;
            Remaining = newQuantity - reservedCount;
        }
    }
}