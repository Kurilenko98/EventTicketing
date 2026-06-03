using Npgsql;

namespace EventTicketing.Infrastructure.Persistence;

public sealed class PostgresDatabaseExceptionAnalyzer : IDatabaseExceptionAnalyzer
{
    public bool IsUniqueConstraintViolation(Exception exception, string? constraintName = null)
    {
        if (ExtractInnerException<PostgresException>(exception) is not { } postgresException)
            return false;

        if (postgresException.SqlState != PostgresErrorCodes.UniqueViolation)
            return false;

        if (constraintName is null)
            return true;

        return string.Equals(postgresException.ConstraintName, constraintName, StringComparison.OrdinalIgnoreCase);
    }

    private static TException? ExtractInnerException<TException>(Exception? exception)
        where TException : Exception
    {
        while (exception is not null)
        {
            if (exception is TException targetedException)
                return targetedException;

            exception = exception.InnerException;
        }

        return null;
    }
}