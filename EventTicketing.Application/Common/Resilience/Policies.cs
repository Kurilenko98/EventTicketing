using Microsoft.EntityFrameworkCore;
using Polly;

namespace EventTicketing.Application.Common.Resilience;

public static class Policies
{
    public static readonly IAsyncPolicy RetryOnConcurrency = Policy
        .Handle<DbUpdateConcurrencyException>()
        .WaitAndRetryAsync(
            retryCount: 3,
            sleepDurationProvider: retryAttempt => TimeSpan.FromMilliseconds(100 * Math.Pow(2, retryAttempt)),
            onRetry: (exception, timeSpan, retryCount, context) =>
            {
                // Логирование можно добавить позже
            });
}