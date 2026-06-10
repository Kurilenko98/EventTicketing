namespace EventTicketing.Domain.Exceptions;

/// <summary>
/// Thrown when an action is denied because the user lacks ownership or admin rights.
/// </summary>
public class UnauthorizedDomainException : DomainException
{
    /// <summary>
    /// Initializes a new instance with a description of the denied action.
    /// </summary>
    public UnauthorizedDomainException(string message) : base(message) { }
}