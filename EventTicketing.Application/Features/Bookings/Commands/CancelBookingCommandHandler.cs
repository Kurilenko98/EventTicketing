using EventTicketing.Application.Common.Constants;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class CancelBookingCommandHandler : IRequestHandler<CancelBookingCommand, Unit>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly ICacheService _cacheService;

    public CancelBookingCommandHandler(
        IApplicationDbContext context,
        TimeProvider timeProvider,
        ICacheService cacheService)
    {
        _context = context;
        _timeProvider = timeProvider;
        _cacheService = cacheService;
    }

    public async Task<Unit> Handle(CancelBookingCommand request, CancellationToken cancellationToken)
    {
        var booking = await _context.Set<Booking>()
            .Include(b => b.Items)
                .ThenInclude(i => i.TicketType)
                    .ThenInclude(tt => tt.Event)
            .Include(b => b.Tickets)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId, cancellationToken);

        if (booking == null)
            throw new EntityNotFoundException(nameof(Booking), request.BookingId);

        if (booking.UserId != request.UserId)
            throw new UnauthorizedDomainException("You are not the owner of this booking.");

        var eventId = booking.Items.FirstOrDefault()?.TicketType?.Event?.Id;

        booking.Cancel();

        await _context.SaveChangesAsync(cancellationToken);

        if (eventId.HasValue)
        {
            await _cacheService.RemoveAsync($"{CacheConstants.EventDetailKeyPrefix}:{eventId.Value}", cancellationToken);
            await _cacheService.RemoveByPatternAsync($"{CacheConstants.EventsListKeyPrefix}:*", cancellationToken);
        }

        return Unit.Value;
    }
}