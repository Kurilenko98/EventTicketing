namespace EventTicketing.Infrastructure.Persistence;

/// <summary>
/// Abstraction for analyzing database provider-specific exceptions.
/// </summary>
public interface IDatabaseExceptionAnalyzer
{
    /// <summary>
    /// Determines whether the given exception represents a unique constraint violation,
    /// optionally checking for a specific constraint name.
    /// </summary>
    /// <param name="exception">The exception to analyze.</param>
    /// <param name="constraintName">Optional constraint name to match.</param>
    /// <returns><c>true</c> if the exception is a unique constraint violation; otherwise <c>false</c>.</returns>
    bool IsUniqueConstraintViolation(Exception exception, string? constraintName = null);
}