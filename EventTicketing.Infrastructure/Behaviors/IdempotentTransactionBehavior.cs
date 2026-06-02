using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Infrastructure.Configurations;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Persistence.Outbox;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Polly;
using Polly.Retry;
using System.Data;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Behaviors;

public sealed class IdempotentTransactionBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IIdempotentCommand<TResponse>
{
    private const string IdempotencyDbConstraintName = "IX_IdempotentRequests_Key";
    private static readonly TimeSpan LockTimeout = TimeSpan.FromMinutes(2);

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ILogger<IdempotentTransactionBehavior<TRequest, TResponse>> _logger;
    private readonly ResiliencePipeline<TResponse> _retryPipeline;

    public IdempotentTransactionBehavior(
        AppDbContext db,
        TimeProvider timeProvider,
        IOptions<JsonOptions> jsonOptions,
        IOptions<ConcurrencyRetryOptions> retryOptions,
        ILogger<IdempotentTransactionBehavior<TRequest, TResponse>> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _jsonOptions = jsonOptions?.Value.JsonSerializerOptions
                        ?? throw new ArgumentNullException(nameof(jsonOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        var opts = retryOptions.Value;
        _retryPipeline = new ResiliencePipelineBuilder<TResponse>()
            .AddRetry(new RetryStrategyOptions<TResponse>
            {
                ShouldHandle = new PredicateBuilder<TResponse>()
                    .Handle<DbUpdateConcurrencyException>(),
                MaxRetryAttempts = opts.MaxRetryAttempts,
                Delay = TimeSpan.FromMilliseconds(opts.DelayMilliseconds),
                BackoffType = DelayBackoffType.Exponential,
                OnRetry = args =>
                {
                    _logger.LogWarning("Concurrency conflict detected for {RequestType}. Retrying attempt {AttemptNumber}.",
                        typeof(TRequest).Name, args.AttemptNumber);
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        var key = request.IdempotencyKey;

        var snapshot = await _db.Set<IdempotentRequest>()
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Key == key, ct);

        if (snapshot is { Status: IdempotentRequestStatus.Completed })
        {
            _logger.LogInformation("Idempotency cache hit for key {Key}.", key);
            return JsonSerializer.Deserialize<TResponse>(snapshot.ResponseJson, _jsonOptions)!;
        }

        if (snapshot is not null && !snapshot.CanBeRetried(_timeProvider.GetUtcNow()))
        {
            throw new IdempotencyConflictException(key);
        }

        var pollyCtx = ResilienceContextPool.Shared.Get(ct);
        try
        {
            return await _retryPipeline.ExecuteAsync(
                callback: ExecuteAttemptAsync,
                context: pollyCtx,
                state: (Key: key, Next: next));
        }
        finally
        {
            ResilienceContextPool.Shared.Return(pollyCtx);
        }
    }

    private async ValueTask<TResponse> ExecuteAttemptAsync(
        ResilienceContext pollyCtx,
        (string Key, RequestHandlerDelegate<TResponse> Next) state)
    {
        var (key, nextDelegate) = state;
        var cancellationToken = pollyCtx.CancellationToken;

        _logger.LogDebug("Executing idempotent transaction attempt for key {Key}.", key);

        var entry = await _db.Set<IdempotentRequest>()
            .FirstOrDefaultAsync(r => r.Key == key, cancellationToken);

        var now = _timeProvider.GetUtcNow();

        if (entry is not null)
        {
            if (entry.Status == IdempotentRequestStatus.Completed)
                return JsonSerializer.Deserialize<TResponse>(entry.ResponseJson, _jsonOptions)!;

            if (!entry.CanBeRetried(now))
                throw new IdempotencyConflictException(key);

            entry.ResetLock(now, LockTimeout);
        }
        else
        {
            entry = new IdempotentRequest(key, now, LockTimeout);
            _db.Set<IdempotentRequest>().Add(entry);
        }

        await using var tx = await _db.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            var response = await nextDelegate();

            entry.Complete(JsonSerializer.Serialize(response, _jsonOptions));

            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return response;
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken);
            _db.ChangeTracker.Clear();

            if (ex is DbUpdateException dbUpdateEx &&
                dbUpdateEx.InnerException is PostgresException pgEx &&
                pgEx.SqlState == PostgresErrorCodes.UniqueViolation &&
                string.Equals(pgEx.ConstraintName, IdempotencyDbConstraintName, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Idempotency unique violation hit for key {Key}. Resolving winner...", key);

                var winner = await _db.Set<IdempotentRequest>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Key == key, cancellationToken);

                if (winner is { Status: IdempotentRequestStatus.Completed })
                    return JsonSerializer.Deserialize<TResponse>(winner.ResponseJson, _jsonOptions)!;

                throw new IdempotencyConflictException(key);
            }

            throw;
        }
    }
}