namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Generates unique ticket numbers for confirmed bookings.
/// </summary>
public interface ITicketNumberGenerator
{
    string Generate();
}