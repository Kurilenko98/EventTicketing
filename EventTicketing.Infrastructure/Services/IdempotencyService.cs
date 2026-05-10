using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace EventTicketing.Infrastructure.Services;

public class IdempotencyService : IIdempotencyService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AppDbContext _scopedContext;
    private readonly TimeProvider _timeProvider;
    private readonly JsonSerializerOptions _jsonOptions;

    // Параметры ожидания (Policy)
    private const int MaxRetryAttempts = 10;
    private const int InitialDelayMs = 100;
    private const int MaxDelayMs = 1000;

    public IdempotencyService(
        IServiceScopeFactory scopeFactory,
        AppDbContext scopedContext,
        TimeProvider timeProvider,
        IOptions<JsonOptions> jsonOptions)
    {
        _scopeFactory = scopeFactory;
        _scopedContext = scopedContext;
        _timeProvider = timeProvider;
        _jsonOptions = jsonOptions.Value.JsonSerializerOptions;
    }

    public async Task<IdempotentResult> TryStartAsync(string key, Type responseType, CancellationToken ct)
    {
        int attempt = 0;
        while (true)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var existing = await context.IdempotentRequests
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Key == key, ct);

            if (existing != null)
            {
                if (existing.ResponseJson != "null")
                {
                    var response = JsonSerializer.Deserialize(existing.ResponseJson, responseType, _jsonOptions);
                    return IdempotentResult.ForExisting(response!);
                }

                if (attempt >= MaxRetryAttempts)
                    return IdempotentResult.ForConflict();

                attempt++;
                var delay = Math.Min(InitialDelayMs * (int)Math.Pow(2, attempt - 1), MaxDelayMs);
                await Task.Delay(delay, ct);
                continue;
            }

            var entry = new IdempotentRequest(key, "null", _timeProvider.GetUtcNow().UtcDateTime);
            context.IdempotentRequests.Add(entry);
            try
            {
                await context.SaveChangesAsync(ct);
                return IdempotentResult.ForStart();
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx
                                               && pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                continue;
            }
        }
    }

    public async Task CompleteAsync<TResponse>(string key, TResponse response, CancellationToken ct)
    {
        var record = await _scopedContext.IdempotentRequests
            .FirstAsync(r => r.Key == key, ct);

        record.UpdateResponseJson(JsonSerializer.Serialize(response, _jsonOptions));
        await _scopedContext.SaveChangesAsync(ct);
    }

    public async Task FailAsync(string key, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var record = await context.IdempotentRequests
            .FirstOrDefaultAsync(r => r.Key == key, ct);

        if (record != null)
        {
            context.IdempotentRequests.Remove(record);
            await context.SaveChangesAsync(ct);
        }
    }
}