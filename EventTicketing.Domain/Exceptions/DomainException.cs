namespace EventTicketing.Domain.Exceptions;

/// <summary>
/// Base class for all domain-specific exceptions. Enables catching at the
/// application boundary without leaking infrastructure errors.
/// </summary>
public abstract class DomainException : Exception
{
    /// <summary>
    /// Initializes a new instance with a message.
    /// </summary>
    protected DomainException(string message) : base(message) { }

    /// <summary>
    /// Initializes a new instance with a message and inner exception.
    /// </summary>
    protected DomainException(string message, Exception innerException) : base(message, innerException) { }
}