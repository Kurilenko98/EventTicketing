namespace EventTicketing.Application.Common.Exceptions;

public sealed class IdentityOperationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public IdentityOperationException(IReadOnlyDictionary<string, string[]> errors)
        : base("Identity operation failed. See details in extended errors.")
    {
        Errors = errors ?? throw new ArgumentNullException(nameof(errors));
    }

    public IdentityOperationException(string code, string description)
        : base($"Identity operation failed: [{code}] {description}")
    {
        Errors = new Dictionary<string, string[]> { { code, [description] } };
    }
}