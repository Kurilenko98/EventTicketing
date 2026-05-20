using EventTicketing.Application.Common.Idempotency;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Services;

public class IdempotencyService : IIdempotencyService
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly JsonSerializerOptions _jsonOptions;

    public IdempotencyService(
        IApplicationDbContext context,
        TimeProvider timeProvider,
        IOptions<JsonOptions> jsonOptions)
    {
        _context = context;
        _timeProvider = timeProvider;
        _jsonOptions = jsonOptions.Value.JsonSerializerOptions;
    }

    public async Task<IdempotentResult> TryStartAsync(string key, Type responseType, CancellationToken ct)
    {
        var now = _timeProvider.GetUtcNow();

        var rowsInserted = await _context.ExecuteSqlAsync(
            $"""
            INSERT INTO "IdempotentRequests" ("Id", "Key", "ResponseJson", "OccurredAt")
            VALUES ({Guid.NewGuid()}, {key}, 'null', {now})
            ON CONFLICT ("Key") DO NOTHING
            """, ct);

        if (rowsInserted == 0)
        {
            var existing = await _context.Query<IdempotentRequest>()
                .FirstOrDefaultAsync(r => r.Key == key, ct);

            if (existing?.ResponseJson is not null && existing.ResponseJson != "null")
            {
                var response = JsonSerializer.Deserialize(
                    existing.ResponseJson, responseType, _jsonOptions);
                return IdempotentResult.ForExisting(response!);
            }

            return IdempotentResult.ForConflict();
        }

        return IdempotentResult.ForStart();
    }

    public async Task CompleteAsync<TResponse>(string key, TResponse response, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(response, _jsonOptions);
        await _context.Query<IdempotentRequest>()
            .Where(r => r.Key == key)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ResponseJson, json), ct);
    }

    public Task FailAsync(string key, CancellationToken ct) => Task.CompletedTask;
}