namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Generates cryptographically unique ticket numbers for confirmed bookings.
/// </summary>
public interface ITicketNumberGenerator
{
    /// <summary>
    /// Produces a new unique ticket number with the format <c>TCK-{timestamp}-{random hex}</c>.
    /// </summary>
    string Generate();
}