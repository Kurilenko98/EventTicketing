namespace EventTicketing.Domain.Constants;

/// <summary>
/// Centralised length and constraint constants for the Event aggregate.
/// </summary>
public static class EventConstraints
{
    /// <summary>
    /// Maximum length of an event title.
    /// </summary>
    public const int TitleMaxLength = 200;

    /// <summary>
    /// Maximum length of an event description.
    /// </summary>
    public const int DescriptionMaxLength = 2000;

    /// <summary>
    /// Maximum length of an event location.
    /// </summary>
    public const int LocationMaxLength = 500;

    /// <summary>
    /// Maximum length of a ticket type name.
    /// </summary>
    public const int TicketTypeNameMaxLength = 100;
}