using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Resilience;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Polly;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class CancelBookingCommandHandler : IRequestHandler<CancelBookingCommand, Unit>
{
    private readonly IApplicationDbContext _context;
    private readonly IAsyncPolicy _retryPolicy;
    private readonly TimeProvider _timeProvider;
    private readonly ICacheService _cacheService;

    public CancelBookingCommandHandler(
        IApplicationDbContext context,
        TimeProvider timeProvider,
        ICacheService cacheService)
    {
        _context = context;
        _retryPolicy = Policies.RetryOnConcurrency;
        _timeProvider = timeProvider;
        _cacheService = cacheService;
    }

    public async Task<Unit> Handle(CancelBookingCommand request, CancellationToken cancellationToken)
    {
        await _retryPolicy.ExecuteAsync(async (ct) =>
        {
            var booking = await _context.Set<Booking>()
                .Include(b => b.Items)
                    .ThenInclude(i => i.TicketType)
                        .ThenInclude(tt => tt.Event)
                .Include(b => b.Tickets)   // ← добавляем загрузку билетов
                .FirstOrDefaultAsync(b => b.Id == request.BookingId, ct);

            if (booking == null)
                throw new EntityNotFoundException(nameof(Booking), request.BookingId);

            if (booking.UserId != request.UserId)
                throw new UnauthorizedDomainException("You are not the owner of this booking.");

            // Получаем EventId до отмены, так как после Cancel навигация может быть недоступна (хотя она остаётся)
            var eventId = booking.Items.FirstOrDefault()?.TicketType?.Event?.Id;

            booking.Cancel();

            // Явно помечаем все затронутые TicketType как изменённые
            foreach (var item in booking.Items)
            {
                _context.Entry(item.TicketType).State = EntityState.Modified;
            }

            await _context.SaveChangesAsync(ct);

            // Инвалидация кэша после успешного сохранения
            if (eventId.HasValue)
            {
                await _cacheService.RemoveAsync($"{CacheConstants.EventDetailKeyPrefix}:{eventId.Value}", cancellationToken);
                await _cacheService.RemoveByPatternAsync($"{CacheConstants.EventsListKeyPrefix}:*", cancellationToken);
            }
        }, cancellationToken);

        return Unit.Value;
    }
}