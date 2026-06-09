using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Services;
using EventTicketing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;

namespace EventTicketing.Infrastructure.Services;

public class BookingExpiryService : IBookingExpiryService
{
    private const int MicroBatchSize = 10;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BookingExpiryService> _logger;

    public BookingExpiryService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<BookingExpiryService> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    // File: \EventTicketing.Infrastructure\Services\BookingExpiryService.cs

    public async Task ProcessExpiredBookingsAsync(CancellationToken ct)
    {
        int totalProcessed = 0;
        bool hasMore = true;

        // ОПТИМИЗАЦИЯ HIGH-LOAD: Выносим Scope и DbContext за пределы цикла.
        // Исключаем connection churning (постоянный запрос/возврат соединений в пул) и лишние аллокации.
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cancellationService = scope.ServiceProvider.GetRequiredService<IBookingCancellationService>();

        while (hasMore && !ct.IsCancellationRequested)
        {
            var now = _timeProvider.GetUtcNow();

            await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            try
            {
                // Строгое приведение статуса к строке (или числу, в зависимости от конфигурации маппинга в EF)
                string statusParam = BookingStatus.Pending.ToString();

                // Безопасный Raw SQL через инструмент .NET 9 (.SqlQuery<T>).
                // Переменные {statusParam} и {now} автоматически преобразуются движком EF Core в параметры СУБД ($1, $2).
                var expiredBookingIds = await context.Database
                    .SqlQuery<Guid>($@"
                    SELECT ""Id""
                    FROM ""Bookings""
                    WHERE ""Status"" = {statusParam} AND ""ExpiresAt"" < {now}
                    ORDER BY ""ExpiresAt""
                    LIMIT {MicroBatchSize}
                    FOR UPDATE SKIP LOCKED")
                    .ToListAsync(ct);

                if (expiredBookingIds.Count == 0)
                {
                    hasMore = false;
                    await tx.CommitAsync(ct);
                    break;
                }

                hasMore = expiredBookingIds.Count == MicroBatchSize;

                // Загружаем сущности по полученным ID в рамках этой же транзакции
                var bookings = await context.Bookings
                    .Where(b => expiredBookingIds.Contains(b.Id))
                    .Include(b => b.Items)
                        .ThenInclude(i => i.TicketType)
                    .ToListAsync(ct);

                foreach (var booking in bookings)
                {
                    cancellationService.ExpireBooking(booking, now);
                    totalProcessed++;
                }

                await context.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (Exception ex) when (IsDeadlockOrLockException(ex, out var sqlState))
            {
                await tx.RollbackAsync(ct);
                _logger.LogWarning(ex,
                    "PostgreSQL lock conflict ({SqlState}) during micro-batch. Aborting current execution chain.",
                    sqlState);
                break;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await tx.RollbackAsync(ct);
                _logger.LogWarning(ex, "Concurrency conflict during micro-batch save. Aborting current execution chain.");
                break;
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync(ct);
                _logger.LogError(ex, "Critical error while processing expired bookings.");
                throw;
            }
            finally
            {
                // КРИТИЧЕСКИ ВАЖНО: Очищаем ChangeTracker после каждого батча.
                // Предотвращает раздувание кучи (памяти) отслеживаемыми сущностями в долгоживущем DbContext.
                context.ChangeTracker.Clear();
            }
        }

        if (totalProcessed > 0)
            _logger.LogInformation("Expired bookings processed: {Count}", totalProcessed);
    }

    private static bool IsDeadlockOrLockException(Exception ex, out string? sqlState)
    {
        sqlState = null;
        var postgresEx = ex as PostgresException ?? (ex as DbUpdateException)?.InnerException as PostgresException;

        if (postgresEx != null && (postgresEx.SqlState == "40P01" || postgresEx.SqlState == "55P03"))
        {
            sqlState = postgresEx.SqlState;
            return true;
        }

        return false;
    }
}