using System;
using System.Collections.Generic;

namespace EventTicketing.Domain.Entities
{
    public class Event
    {
        public Guid Id { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }
        public DateTimeOffset StartDate { get; private set; }
        public DateTimeOffset EndDate { get; private set; }
        public string Location { get; private set; }
        public DateTimeOffset CreatedAt { get; private set; }
        public Guid OrganizerId { get; private set; }

        public ICollection<TicketType> TicketTypes { get; private set; } = new List<TicketType>();

        public Event(string title, string description, DateTimeOffset startDate, DateTimeOffset endDate, string location, Guid organizerId, DateTimeOffset createdAt)
        {
            Id = Guid.NewGuid();
            Title = title;
            Description = description;
            StartDate = startDate;
            EndDate = endDate;
            Location = location;
            OrganizerId = organizerId;
            CreatedAt = createdAt;
        }

        private Event() { }

        public void UpdateDetails(string title, string description, DateTimeOffset startDate, DateTimeOffset endDate, string location)
        {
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