using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Polly;

namespace EventTicketing.Infrastructure.Behaviors;

public class ConcurrencyRetryBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IConcurrentCommand, IRequest<TResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly IAsyncPolicy _retryPolicy;

    public ConcurrencyRetryBehavior(IApplicationDbContext context)
    {
        _context = context;

        _retryPolicy = Policy
            .Handle<DbUpdateConcurrencyException>()
            .WaitAndRetryAsync(3,
                retryAttempt => TimeSpan.FromMilliseconds(100 * Math.Pow(2, retryAttempt)),
                onRetryAsync: async (exception, _, _) =>
                {
                    var dbEx = (DbUpdateConcurrencyException)exception;
                    foreach (var entry in dbEx.Entries)
                    {
                        await entry.ReloadAsync();
                    }
                });
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        return await _retryPolicy.ExecuteAsync(async ct => await next(), cancellationToken);
    }
}