using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Infrastructure.Persistence;
using EventTicketing.Infrastructure.Persistence.Outbox;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Services;

public class IdempotencyService : IIdempotencyService
{
    private readonly AppDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly JsonSerializerOptions _jsonOptions;

    public IdempotencyService(
        AppDbContext context,
        TimeProvider timeProvider,
        IOptions<JsonOptions> jsonOptions)
    {
        _context = context;
        _timeProvider = timeProvider;
        _jsonOptions = jsonOptions.Value.JsonSerializerOptions;
    }

    // EventTicketing.Infrastructure/Services/IdempotencyService.cs
    public async Task<IdempotentResult> TryStartAsync(string key, Type responseType, CancellationToken ct)
    {
        var existing = await _context.Set<IdempotentRequest>()
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Key == key, ct);

        if (existing != null)
        {
            if (existing.Status == IdempotentRequestStatus.Completed)
            {
                var resp = JsonSerializer.Deserialize(existing.ResponseJson, responseType, _jsonOptions);
                return IdempotentResult.ForExisting(resp!);
            }

            // Если запись в статусе Processing, но таймаут истёк – разрешаем повтор (будет обработано в behavior)
            if (existing.CanBeRetried(_timeProvider.GetUtcNow()))
                return IdempotentResult.ForStart(); // поведение сбросит блокировку

            return IdempotentResult.ForConflict();
        }

        var newRequest = new IdempotentRequest(key, _timeProvider.GetUtcNow(), TimeSpan.FromMinutes(2));
        _context.Set<IdempotentRequest>().Add(newRequest);
        return IdempotentResult.ForStart();
    }

    // CompleteAsync обновляет существующую запись через Local View (без изменений)

    public Task CompleteAsync<TResponse>(string key, TResponse response, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(response, _jsonOptions);

        // Ищем в Local View — сущность была добавлена в этом же контексте
        var tracked = _context.Set<IdempotentRequest>()
            .Local
            .FirstOrDefault(r => r.Key == key)
            ?? throw new InvalidOperationException(
                $"Idempotent request '{key}' is not tracked in the current unit of work.");

        tracked.Complete(json);      // мутация в памяти, сохранение — при SaveChangesAsync
        return Task.CompletedTask;
    }

    public Task FailAsync(string key, CancellationToken ct) => Task.CompletedTask;
}