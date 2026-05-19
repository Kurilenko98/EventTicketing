using EventTicketing.Domain.Common;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;
using System;
using System.Collections.Generic;

namespace EventTicketing.Domain.Entities
{
    public class TicketType : BaseEntity
    {
        public Guid Id { get; private set; }
        public string Name { get; private set; } = null!;
        public decimal Price { get; private set; }
        public int Quantity { get; private set; }
        public int Remaining { get; private set; }
        public Guid EventId { get; private set; }
        public Event Event { get; private set; } = null!;

        public TicketType(string name, decimal price, int quantity, Guid eventId)
        {
            Id = Guid.NewGuid();
            Name = name;
            Price = price;
            Quantity = quantity;
            Remaining = quantity;
            EventId = eventId;
        }

        private TicketType() { }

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

        public void Release(int quantity)
        {
            if (quantity <= 0)
                throw new ArgumentException("Quantity must be positive.");
            if (Remaining + quantity > Quantity)
                throw new InvalidOperationException("Cannot release more than originally available.");
            Remaining += quantity;
            AddDomainEvent(new EventCapacityChangedEvent(EventId));
        }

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