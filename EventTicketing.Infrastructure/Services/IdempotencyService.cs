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
    private readonly AppDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly JsonSerializerOptions _jsonOptions;

    public IdempotencyService(AppDbContext context, TimeProvider timeProvider, IOptions<JsonOptions> jsonOptions)
    {
        _context = context;
        _timeProvider = timeProvider;
        _jsonOptions = jsonOptions.Value.JsonSerializerOptions;
    }

    public async Task<IdempotentResult> TryStartAsync(string key, Type responseType, CancellationToken ct)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            var existing = await _context.IdempotentRequests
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
            _context.IdempotentRequests.Add(entry);

            // Savepoint перед вставкой, чтобы не убить основную транзакцию
            var savepointName = $"idempotency_{attempt}";
            await _context.Database.CurrentTransaction!.CreateSavepointAsync(savepointName, ct);

            try
            {
                await _context.SaveChangesAsync(ct);
                return IdempotentResult.ForStart();
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx
                                               && pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                await _context.Database.CurrentTransaction.RollbackToSavepointAsync(savepointName, ct);
                _context.ChangeTracker.Clear();
            }
        }

        return IdempotentResult.ForConflict();
    }

    public async Task CompleteAsync<TResponse>(string key, TResponse response, CancellationToken ct)
    {
        var record = await _context.IdempotentRequests.FirstAsync(r => r.Key == key, ct);
        record.UpdateResponseJson(JsonSerializer.Serialize(response, _jsonOptions));
        await _context.SaveChangesAsync(ct);
    }

    public Task FailAsync(string key, CancellationToken ct)
    {
        _context.ChangeTracker.Clear();
        return Task.CompletedTask;
    }
}
