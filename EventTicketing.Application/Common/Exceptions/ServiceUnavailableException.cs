namespace EventTicketing.Application.Common.Exceptions;

/// <summary>
/// Thrown when a downstream service or resource is temporarily unavailable.
/// Used, for example, when the distributed cache infrastructure fails and
/// load-shedding is activated.
/// </summary>
public class ServiceUnavailableException : Exception
{
    /// <summary>
    /// Initializes a new instance with a message.
    /// </summary>
    public ServiceUnavailableException(string message) : base(message) { }

    /// <summary>
    /// Initializes a new instance with a message and inner exception.
    /// </summary>
    public ServiceUnavailableException(string message, Exception inner) : base(message, inner) { }
}