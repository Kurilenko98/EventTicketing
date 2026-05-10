using System;
using System.Threading;
using System.Threading.Tasks;

namespace EventTicketing.Application.Common.Idempotency;

public interface IIdempotencyService
{
    Task<IdempotentResult> TryStartAsync(string key, Type responseType, CancellationToken cancellationToken);
    Task CompleteAsync<TResponse>(string key, TResponse response, CancellationToken cancellationToken);
    Task FailAsync(string key, CancellationToken cancellationToken);
}