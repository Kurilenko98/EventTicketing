using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Idempotency;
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

/// <summary>
/// Объединённый behavior: идемпотентность + транзакция + retry.
/// Применяется только к командам, реализующим <see cref="IIdempotentCommand{TResponse}"/>.
/// </summary>
public sealed class IdempotentTransactionBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IIdempotentCommand<TResponse>
{
    // ──────────────────────────────────────────────────────────────
    // Константы
    // ──────────────────────────────────────────────────────────────
    private static readonly TimeSpan LockTimeout = TimeSpan.FromMinutes(2);

    // Polly повторяет ТОЛЬКО при оптимистичных конфликтах (конкурентное изменение агрегата).
    // Уникальное нарушение 23505 перехватывается вручную внутри catch-блока
    // и никогда не доходит до Polly.
    private static readonly ResiliencePipeline<TResponse> RetryPipeline =
        new ResiliencePipelineBuilder<TResponse>()
            .AddRetry(new RetryStrategyOptions<TResponse>
            {
                ShouldHandle = new PredicateBuilder<TResponse>().Handle<DbUpdateConcurrencyException>(),
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromMilliseconds(100),
                BackoffType = DelayBackoffType.Exponential,
            })
            .Build();

    private static readonly ResiliencePropertyKey<ILogger> LoggerKey = new("ITB_Logger");

    // ──────────────────────────────────────────────────────────────
    // Зависимости
    // ──────────────────────────────────────────────────────────────
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ILogger<IdempotentTransactionBehavior<TRequest, TResponse>> _logger;

    public IdempotentTransactionBehavior(
        AppDbContext db,
        TimeProvider timeProvider,
        IOptions<JsonOptions> jsonOptions,
        ILogger<IdempotentTransactionBehavior<TRequest, TResponse>> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _jsonOptions = jsonOptions?.Value.JsonSerializerOptions
                        ?? throw new ArgumentNullException(nameof(jsonOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    // ──────────────────────────────────────────────────────────────
    // Pipeline
    // ──────────────────────────────────────────────────────────────
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        var key = request.IdempotencyKey;

        // ── Fast-path: проверка существующей завершённой записи (без трекинга) ──
        var snapshot = await _db.Set<IdempotentRequest>()
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Key == key, ct);

        if (snapshot is { Status: IdempotentRequestStatus.Completed })
        {
            _logger.LogDebug("Idempotency cache hit for key {Key}", key);
            return JsonSerializer.Deserialize<TResponse>(snapshot.ResponseJson, _jsonOptions)!;
        }

        // Активная блокировка другого запроса → 409 Conflict
        if (snapshot is not null && !snapshot.CanBeRetried(_timeProvider.GetUtcNow()))
            throw new IdempotencyConflictException(key);

        // ── Slow-path: захват блокировки + транзакция + retry ──
        var pollyCtx = ResilienceContextPool.Shared.Get(ct);
        pollyCtx.Properties.Set(LoggerKey, _logger);

        try
        {
            return await RetryPipeline.ExecuteAsync(
                callback: ExecuteAttemptAsync,
                context: pollyCtx,
                // Состояние передаём через value-tuple, чтобы избежать замыканий
                state: (Db: _db, Key: key, Tp: _timeProvider, Opts: _jsonOptions, Next: next));
        }
        finally
        {
            ResilienceContextPool.Shared.Return(pollyCtx);
        }
    }

    // ──────────────────────────────────────────────────────────────
    // Одна попытка (вызывается на каждом retry-витке Polly)
    // ──────────────────────────────────────────────────────────────
    private static async ValueTask<TResponse> ExecuteAttemptAsync(
        ResilienceContext pollyCtx,
        (AppDbContext Db, string Key, TimeProvider Tp,
         JsonSerializerOptions Opts, RequestHandlerDelegate<TResponse> Next) state)
    {
        var (db, key, tp, opts, nextDelegate) = state;

        if (pollyCtx.Properties.TryGetValue(LoggerKey, out var logger))
            logger.LogDebug("IdempotentTx attempt for key {Key}", key);

        // ── 1. Заново читаем / создаём запись С трекингом ──────────────────
        //    (после ChangeTracker.Clear() трекер пуст, поэтому делаем это
        //    НА КАЖДОМ витке, а не только на первом)
        var entry = await db.Set<IdempotentRequest>()
            .FirstOrDefaultAsync(r => r.Key == key, pollyCtx.CancellationToken);  // WITH tracking

        var now = tp.GetUtcNow();

        if (entry is not null)
        {
            // Конкурентный запрос уже завершился — возвращаем его ответ
            if (entry.Status == IdempotentRequestStatus.Completed)
                return JsonSerializer.Deserialize<TResponse>(entry.ResponseJson, opts)!;

            // Блокировка ещё активна — 409
            if (!entry.CanBeRetried(now))
                throw new IdempotencyConflictException(key);

            // Блокировка истекла (упавший предыдущий экземпляр) — перезахватываем
            entry.ResetLock(now, LockTimeout);
        }
        else
        {
            entry = new IdempotentRequest(key, now, LockTimeout);
            db.Set<IdempotentRequest>().Add(entry);
        }

        // ── 2. Транзакция ────────────────────────────────────────────────────
        await using var tx = await db.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, pollyCtx.CancellationToken);

        try
        {
            // Вызываем следующий handler в пайплайне.
            // Хендлер может вызвать _uow.SaveChangesAsync() внутри себя —
            // это сохранит IdempotentRequest (Status=Processing, ResponseJson="{}") и
            // доменные сущности в рамках уже открытой транзакции.
            var response = await nextDelegate();

            // После успешного выполнения хендлера помечаем запись как Completed.
            // entry всё ещё tracked (ChangeTracker не очищался в try-ветке).
            entry.Complete(JsonSerializer.Serialize(response, opts));

            // Сохраняем финальное состояние (UPDATE ResponseJson + Status)
            await db.SaveChangesAsync(pollyCtx.CancellationToken);
            await tx.CommitAsync(pollyCtx.CancellationToken);

            return response;
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(pollyCtx.CancellationToken);

            // После rollback необходимо очистить трекер: EF может содержать
            // partial state доменных сущностей, которые нельзя повторно сохранять.
            // На следующем витке retry мы перечитаем всё заново.
            db.ChangeTracker.Clear();

            // ── Уникальное нарушение 23505: гонка двух параллельных запросов ──
            // Оба прочитали null → оба попытались INSERT → один упал.
            // НЕ передаём в Polly retry, обрабатываем явно.
            if (ex is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } })
            {
                if (logger is not null)
                    logger.LogWarning("Idempotency unique violation for key {Key}; checking winner", key);

                var winner = await db.Set<IdempotentRequest>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Key == key, pollyCtx.CancellationToken);

                if (winner is { Status: IdempotentRequestStatus.Completed })
                    return JsonSerializer.Deserialize<TResponse>(winner.ResponseJson, opts)!;

                // Победитель ещё не завершил обработку → клиент получит 409
                throw new IdempotencyConflictException(key);
            }

            // DbUpdateConcurrencyException и другие транзиентные ошибки →
            // Polly решает, делать retry или нет (см. ShouldHandle выше).
            throw;
        }
    }
}