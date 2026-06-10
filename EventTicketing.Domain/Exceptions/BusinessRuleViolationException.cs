namespace EventTicketing.Domain.Exceptions;

/// <summary>
/// Thrown when a core business invariant is violated (e.g., not enough tickets,
/// cannot delete a ticket type with bookings).
/// </summary>
public class BusinessRuleViolationException : DomainException
{
    /// <summary>
    /// Initializes a new instance with a message describing the violated rule.
    /// </summary>
    public BusinessRuleViolationException(string message) : base(message) { }
}