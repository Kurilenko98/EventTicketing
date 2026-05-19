using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Services;

public class IdempotencyService : IIdempotencyService
{
    private readonly IApplicationDbContext _context;
    private readonly IChangeTrackerCleaner _changeTrackerCleaner;
    private readonly TimeProvider _timeProvider;
    private readonly JsonSerializerOptions _jsonOptions;

    public IdempotencyService(
        IApplicationDbContext context,
        IChangeTrackerCleaner changeTrackerCleaner,
        TimeProvider timeProvider,
        IOptions<JsonOptions> jsonOptions)
    {
        _context = context;
        _changeTrackerCleaner = changeTrackerCleaner;
        _timeProvider = timeProvider;
        _jsonOptions = jsonOptions.Value.JsonSerializerOptions;
    }

    public async Task<IdempotentResult> TryStartAsync(string key, Type responseType, CancellationToken ct)
    {
        var transaction = _context.CurrentTransaction
            ?? throw new InvalidOperationException("No active transaction for idempotency handling.");

        for (int attempt = 0; attempt < 20; attempt++)
        {
            var savepointName = $"idempotency_{attempt}";
            await transaction.CreateSavepointAsync(savepointName, ct);

            try
            {
                var existing = await _context.Set<IdempotentRequest>()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Key == key, ct);

                if (existing is not null)
                {
                    if (existing.ResponseJson != "null")
                    {
                        var response = JsonSerializer.Deserialize(existing.ResponseJson, responseType, _jsonOptions);
                        return IdempotentResult.ForExisting(response!);
                    }

                    await Task.Delay(TimeSpan.FromMilliseconds(100), ct);
                    continue;
                }

                var entry = new IdempotentRequest(key, "null", _timeProvider.GetUtcNow());
                _context.Add(entry);
                await _context.SaveChangesAsync(ct);
                return IdempotentResult.ForStart();
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx
                                               && pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                await transaction.RollbackToSavepointAsync(savepointName, ct);
                _changeTrackerCleaner.Clear();
            }
        }

        return IdempotentResult.ForConflict();
    }

    public async Task CompleteAsync<TResponse>(string key, TResponse response, CancellationToken ct)
    {
        var record = await _context.Set<IdempotentRequest>().FirstAsync(r => r.Key == key, ct);
        record.UpdateResponseJson(JsonSerializer.Serialize(response, _jsonOptions));
        await _context.SaveChangesAsync(ct);
    }

    public Task FailAsync(string key, CancellationToken ct)
    {
        _changeTrackerCleaner.Clear();
        return Task.CompletedTask;
    }
}