using System;
using System;
using System.Collections.Generic;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace EventTicketing.Domain.Entities
{
    public class Event
    {
        public Guid Id { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }
        public DateTime StartDate { get; private set; }
        public DateTime EndDate { get; private set; }
        public string Location { get; private set; }
        public DateTime CreatedAt { get; private set; }

        // Навигационное свойство
        public ICollection<TicketType> TicketTypes { get; private set; } = new List<TicketType>();

        // Конструктор для создания нового мероприятия
        public Event(string title, string description, DateTime startDate, DateTime endDate, string location)
        {
            Id = Guid.NewGuid();
            Title = title;
            Description = description;
            StartDate = startDate;
            EndDate = endDate;
            Location = location;
            CreatedAt = DateTime.UtcNow;
        }

        // Пустой конструктор для EF Core (private)
        private Event() { }
        public void UpdateDetails(string title, string description, DateTime startDate, DateTime endDate, string location)
        {
            // Простейшая валидация (можно расширить)
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Title cannot be empty", nameof(title));
            if (startDate >= endDate)
                throw new ArgumentException("End date must be after start date", nameof(endDate));

            Title = title;
            Description = description;
            StartDate = startDate;
            EndDate = endDate;
            Location = location;
        }
    }
}