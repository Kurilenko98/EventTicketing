namespace EventTicketing.Domain.Enums
{
    /// <summary>
    /// Represents the lifecycle status of a booking.
    /// </summary>
    public enum BookingStatus
    {
        /// <summary>The booking is awaiting confirmation and will expire if not confirmed.</summary>
        Pending,
        /// <summary>The booking has been confirmed and tickets were generated.</summary>
        Confirmed,
        /// <summary>The booking was cancelled by the user or system.</summary>
        Cancelled,
        /// <summary>The booking expired before confirmation, releasing reserved inventory.</summary>
        Expired
    }
}