namespace EventTicketing.Domain.Enums
{
    /// <summary>
    /// Represents the lifecycle status of a single ticket.
    /// </summary>
    public enum TicketStatus
    {
        /// <summary>The ticket is valid and can be used for entry.</summary>
        Active,
        /// <summary>The ticket has been used for event entry.</summary>
        Used,
        /// <summary>The ticket was refunded after cancellation.</summary>
        Refunded
    }
}