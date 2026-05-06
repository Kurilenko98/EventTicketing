using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Behaviors;

public class IdempotentCommandBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IIdempotentMarker
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<IdempotentCommandBehavior<TRequest, TResponse>> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public IdempotentCommandBehavior(
        IApplicationDbContext dbContext,
        IHttpContextAccessor httpContextAccessor,
        TimeProvider timeProvider,
        ILogger<IdempotentCommandBehavior<TRequest, TResponse>> logger,
        IOptions<JsonOptions> jsonOptions)
    {
        _dbContext = dbContext;
        _httpContextAccessor = httpContextAccessor;
        _timeProvider = timeProvider;
        _logger = logger;
        _jsonOptions = jsonOptions.Value.JsonSerializerOptions;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext == null)
        {
            _logger.LogDebug("No HttpContext available, skipping idempotency check.");
            return await next();
        }

        var key = httpContext.Request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrEmpty(key))
            throw new InvalidOperationException("Idempotency-Key header is required.");

        // 1. Пытаемся атомарно занять ключ, вставляя маркер "null"
        var reservationTimestamp = _timeProvider.GetUtcNow().UtcDateTime;
        var affected = await _dbContext.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO public."IdempotentRequests" ("Id", "Key", "ResponseJson", "OccurredAt")
            VALUES ({Guid.NewGuid()}, {key}, 'null'::jsonb, {reservationTimestamp})
            ON CONFLICT ("Key") DO NOTHING
        """, ct);

        if (affected == 0)
        {
            // Другой поток уже занял ключ → ждём готового ответа
            var existing = await WaitForCompletionOrGetResultAsync(key, reservationTimestamp, ct);
            return DeserializeResponse(existing.ResponseJson);
        }

        // 2. Мы владеем ключом – выполняем бизнес-логику (транзакция уже открыта снаружи)
        var response = await next();

        // 3. Обновляем запись финальным ответом
        var json = JsonSerializer.Serialize(response, _jsonOptions);
        await _dbContext.ExecuteSqlInterpolatedAsync($"""
            UPDATE public."IdempotentRequests" SET "ResponseJson" = {json}::jsonb WHERE "Key" = {key}
        """, ct);

        return response;
    }

    private async Task<IdempotentRequest> WaitForCompletionOrGetResultAsync(string key, DateTime reservationTimestamp, CancellationToken ct)
    {
        var deadline = _timeProvider.GetUtcNow().UtcDateTime + TimeSpan.FromSeconds(2);
        while (_timeProvider.GetUtcNow().UtcDateTime < deadline)
        {
            var existing = await _dbContext.Set<IdempotentRequest>()
                .AsNoTracking()
                .FirstAsync(e => e.Key == key, ct);

            // Пока ResponseJson равен "null" – запрос ещё обрабатывается
            if (existing.ResponseJson != "null")
                return existing;

            await Task.Delay(100, ct);
        }

        throw new InvalidOperationException($"Request with key '{key}' is taking too long. Please retry later.");
    }

    private TResponse DeserializeResponse(string json)
    {
        if (json == "null")
            throw new InvalidOperationException("Completed idempotent request has no response.");

        var result = JsonSerializer.Deserialize<TResponse>(json, _jsonOptions);
        return result ?? throw new InvalidOperationException("Failed to deserialize idempotent response.");
    }
}