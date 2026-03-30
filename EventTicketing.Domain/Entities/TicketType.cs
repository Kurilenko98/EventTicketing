using System;
using System.Collections.Generic;

namespace EventTicketing.Domain.Entities
{
    public class TicketType
    {
        public Guid Id { get; private set; }
        public string Name { get; private set; }
        public decimal Price { get; private set; }
        public int Quantity { get; private set; }          // общее количество
        public int Remaining { get; private set; }         // доступно для продажи
        public Guid EventId { get; private set; }
        public Event Event { get; private set; }

        // Версия для оптимистической блокировки (будет использована EF Core)
        public byte[] RowVersion { get; private set; }

        // Навигационное свойство
        public ICollection<BookingItem> BookingItems { get; private set; } = new List<BookingItem>();

        public TicketType(string name, decimal price, int quantity, Guid eventId)
        {
            Id = Guid.NewGuid();
            Name = name;
            Price = price;
            Quantity = quantity;
            Remaining = quantity;          // изначально все доступны
            EventId = eventId;
        }

        private TicketType() { }
    }
}