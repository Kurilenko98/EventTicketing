using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Data;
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

        var strategy = _dbContext.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            var existing = await _dbContext.Set<IdempotentRequest>()
                .FirstOrDefaultAsync(r => r.Key == key, ct);

            if (existing != null)
            {
                _logger.LogInformation("Idempotent key {Key} hit, returning cached response.", key);
                await tx.CommitAsync(ct);
                return JsonSerializer.Deserialize<TResponse>(existing.ResponseJson, _jsonOptions)!;
            }

            TResponse response = await next();

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            _dbContext.Add(new IdempotentRequest(key, JsonSerializer.Serialize(response, _jsonOptions), now));
            await _dbContext.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return response;
        });
    }
}