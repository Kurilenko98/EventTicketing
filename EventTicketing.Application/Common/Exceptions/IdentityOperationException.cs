namespace EventTicketing.Application.Common.Exceptions;

/// <summary>
/// Thrown when an operation on the identity system (user creation, role
/// assignment) fails. Carries the detailed errors grouped by code.
/// </summary>
public sealed class IdentityOperationException : Exception
{
    /// <summary>
    /// The errors produced by the identity operation, keyed by error code.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    /// <summary>
    /// Initializes a new instance with a full error dictionary.
    /// </summary>
    /// <param name="errors">The error details, must not be <c>null</c>.</param>
    public IdentityOperationException(IReadOnlyDictionary<string, string[]> errors)
        : base("Identity operation failed. See details in extended errors.")
    {
        Errors = errors ?? throw new ArgumentNullException(nameof(errors));
    }

    /// <summary>
    /// Initializes a new instance with a single error code and description.
    /// </summary>
    /// <param name="code">The error code.</param>
    /// <param name="description">A human-readable description of the error.</param>
    public IdentityOperationException(string code, string description)
        : base($"Identity operation failed: [{code}] {description}")
    {
        Errors = new Dictionary<string, string[]> { { code, [description] } };
    }
}