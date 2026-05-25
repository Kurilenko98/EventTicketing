namespace EventTicketing.Application.Common.Options;

public class BookingOptions
{
    public const string SectionName = "Booking";
    public TimeSpan ReservationDuration { get; set; } = TimeSpan.FromMinutes(10);
}