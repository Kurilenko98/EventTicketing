namespace EventTicketing.Infrastructure.Persistence;

public interface IDatabaseExceptionAnalyzer
{
    bool IsUniqueConstraintViolation(Exception exception, string? constraintName = null);
}