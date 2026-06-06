using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Infrastructure.Configurations;
using EventTicketing.Infrastructure.Options;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Persistence.Outbox;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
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
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _timeProvider;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ILogger<IdempotentTransactionBehavior<TRequest, TResponse>> _logger;
    private readonly IDatabaseExceptionAnalyzer _dbExceptionAnalyzer;
    private readonly ResiliencePipeline<TResponse> _retryPipeline;

    public IdempotentTransactionBehavior(
        AppDbContext db,
        IUnitOfWork uow,
        TimeProvider timeProvider,
        InfrastructureJsonOptions jsonOptions,
        IOptions<ConcurrencyRetryOptions> retryOptions,
        ILogger<IdempotentTransactionBehavior<TRequest, TResponse>> logger,
        IDatabaseExceptionAnalyzer dbExceptionAnalyzer)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _jsonOptions = jsonOptions?.SerializerOptions ?? throw new ArgumentNullException(nameof(jsonOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dbExceptionAnalyzer = dbExceptionAnalyzer ?? throw new ArgumentNullException(nameof(dbExceptionAnalyzer));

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
            _logger.LogInformation("Idempotency cache hit (fast-path) for key {Key}.", key);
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
        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            // Очистка трекера перед каждой попыткой ExecutionStrategy для предотвращения конфликтов сущностей
            _db.ChangeTracker.Clear();

            await using var tx = await _uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            try
            {
                var entry = await _db.Set<IdempotentRequest>()
                    .FirstOrDefaultAsync(r => r.Key == key, cancellationToken);

                var now = _timeProvider.GetUtcNow();

                if (entry is not null)
                {
                    if (entry.Status == IdempotentRequestStatus.Completed)
                    {
                        await tx.RollbackAsync(cancellationToken);
                        return JsonSerializer.Deserialize<TResponse>(entry.ResponseJson, _jsonOptions)!;
                    }

                    if (!entry.CanBeRetried(now))
                        throw new IdempotencyConflictException(key);

                    entry.ResetLock(now, LockTimeout);
                }
                else
                {
                    entry = new IdempotentRequest(key, now, LockTimeout);
                    _db.Set<IdempotentRequest>().Add(entry);
                }

                await _db.SaveChangesAsync(cancellationToken);

                var response = await nextDelegate();

                entry.Complete(JsonSerializer.Serialize(response, _jsonOptions));

                await _db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);

                return response;
            }
            catch (Exception ex)
            {
                try
                {
                    await tx.RollbackAsync(cancellationToken);
                }
                catch (Exception rollbackEx)
                {
                    _logger.LogError(rollbackEx, "Failed to rollback transaction for key {Key}.", key);
                }

                _db.ChangeTracker.Clear();

                if (_dbExceptionAnalyzer.IsUniqueConstraintViolation(ex, IdempotencyDbConstraintName))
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
        });
    }
}