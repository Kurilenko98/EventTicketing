using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;

namespace EventTicketing.Infrastructure.Behaviors;

public class ScopedRetryBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ResiliencePipeline _retryPipeline;
    private readonly IChangeTrackerCleaner _cleaner;
    private readonly ILogger<ScopedRetryBehavior<TRequest, TResponse>> _logger;

    public ScopedRetryBehavior(
        IChangeTrackerCleaner cleaner,
        ILogger<ScopedRetryBehavior<TRequest, TResponse>> logger)
    {
        _cleaner = cleaner;
        _logger = logger;

        _retryPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<DbUpdateConcurrencyException>(),
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromMilliseconds(100),
                BackoffType = DelayBackoffType.Exponential,
                OnRetry = args =>
                {
                    _logger.LogWarning("Concurrency conflict, retrying attempt {AttemptNumber}", args.AttemptNumber);
                    _cleaner.Clear();
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        return await _retryPipeline.ExecuteAsync(async ct => await next(), cancellationToken);
    }
}