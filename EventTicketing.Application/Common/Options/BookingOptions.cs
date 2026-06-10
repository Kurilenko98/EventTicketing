namespace EventTicketing.Application.Common.Options;

/// <summary>
/// Configuration options for the booking reservation lifecycle.
/// Bound from the <c>Booking</c> configuration section.
/// </summary>
public class BookingOptions
{
    /// <summary>
    /// The configuration section name.
    /// </summary>
    public const string SectionName = "Booking";

    /// <summary>
    /// The time a pending booking remains valid before it is automatically
    /// expired. Defaults to 10 minutes.
    /// </summary>
    public TimeSpan ReservationDuration { get; set; } = TimeSpan.FromMinutes(10);
}