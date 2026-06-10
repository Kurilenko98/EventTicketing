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

/// <summary>
/// MediatR pipeline behavior that guarantees idempotent execution of commands
/// implementing <see cref="IIdempotentCommand{TResponse}"/>. Uses an
/// <see cref="IdempotentRequest"/> record in the database as a locking and
/// caching mechanism, with a retry policy for concurrency conflicts.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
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
    private readonly ICurrentUserService _currentUserService;
    private readonly ResiliencePipeline<TResponse> _retryPipeline;

    /// <summary>
    /// Initializes the behavior with all required dependencies and builds the
    /// retry pipeline for <see cref="DbUpdateConcurrencyException"/>.
    /// </summary>
    public IdempotentTransactionBehavior(
        AppDbContext db,
        IUnitOfWork uow,
        TimeProvider timeProvider,
        InfrastructureJsonOptions jsonOptions,
        IOptions<ConcurrencyRetryOptions> retryOptions,
        ILogger<IdempotentTransactionBehavior<TRequest, TResponse>> logger,
        IDatabaseExceptionAnalyzer dbExceptionAnalyzer,
        ICurrentUserService currentUserService)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _jsonOptions = jsonOptions?.SerializerOptions ?? throw new ArgumentNullException(nameof(jsonOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dbExceptionAnalyzer = dbExceptionAnalyzer ?? throw new ArgumentNullException(nameof(dbExceptionAnalyzer));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));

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

    /// <inheritdoc/>
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        var userId = _currentUserService.GetRequiredUserId();
        var idempotencyKey = request.IdempotencyKey;
        var dbKey = $"{userId}:{idempotencyKey}";

        // Fast-path: read-only snapshot outside transaction
        var snapshot = await _db.Set<IdempotentRequest>()
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Key == dbKey, ct);

        if (snapshot is { Status: IdempotentRequestStatus.Completed })
        {
            _logger.LogInformation("Idempotency cache hit (fast-path) for key {Key}.", dbKey);
            return JsonSerializer.Deserialize<TResponse>(snapshot.ResponseJson, _jsonOptions)!;
        }

        if (snapshot is not null && !snapshot.CanBeRetried(_timeProvider.GetUtcNow()))
        {
            throw new IdempotencyConflictException(dbKey);
        }

        var pollyCtx = ResilienceContextPool.Shared.Get(ct);
        try
        {
            return await _retryPipeline.ExecuteAsync(
                callback: async ctx =>
                {
                    return await ExecuteAttemptAsync(dbKey, next, ctx.CancellationToken);
                },
                context: pollyCtx);
        }
        finally
        {
            ResilienceContextPool.Shared.Return(pollyCtx);
        }
    }

    private async ValueTask<TResponse> ExecuteAttemptAsync(
        string dbKey,
        RequestHandlerDelegate<TResponse> nextDelegate,
        CancellationToken cancellationToken)
    {
        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();

            await using var tx = await _uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            try
            {
                var entry = await _db.Set<IdempotentRequest>()
                    .FirstOrDefaultAsync(r => r.Key == dbKey, cancellationToken);

                var now = _timeProvider.GetUtcNow();

                if (entry is not null)
                {
                    if (entry.Status == IdempotentRequestStatus.Completed)
                    {
                        await tx.RollbackAsync(cancellationToken);
                        return JsonSerializer.Deserialize<TResponse>(entry.ResponseJson, _jsonOptions)!;
                    }

                    if (!entry.CanBeRetried(now))
                        throw new IdempotencyConflictException(dbKey);

                    entry.ResetLock(now, LockTimeout);
                }
                else
                {
                    entry = new IdempotentRequest(dbKey, now, LockTimeout);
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
                    _logger.LogError(rollbackEx, "Failed to rollback transaction for key {Key}.", dbKey);
                }

                _db.ChangeTracker.Clear();

                if (_dbExceptionAnalyzer.IsUniqueConstraintViolation(ex, IdempotencyDbConstraintName))
                {
                    _logger.LogWarning("Idempotency unique violation hit for key {Key}. Resolving winner...", dbKey);

                    var winner = await _db.Set<IdempotentRequest>()
                        .AsNoTracking()
                        .FirstOrDefaultAsync(r => r.Key == dbKey, cancellationToken);

                    if (winner is { Status: IdempotentRequestStatus.Completed })
                        return JsonSerializer.Deserialize<TResponse>(winner.ResponseJson, _jsonOptions)!;

                    throw new IdempotencyConflictException(dbKey);
                }

                throw;
            }
        });
    }
}