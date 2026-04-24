using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Resilience;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Polly;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class CreateBookingCommandHandler : IRequestHandler<CreateBookingCommand, CreateBookingResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IAsyncPolicy _retryPolicy;
    private readonly TimeProvider _timeProvider;

    public CreateBookingCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _retryPolicy = Policies.RetryOnConcurrency;
        _timeProvider = timeProvider;
    }

    public async Task<CreateBookingResult> Handle(CreateBookingCommand request, CancellationToken cancellationToken)
    {
        return await _retryPolicy.ExecuteAsync(async (ct) =>
        {
            // Загружаем мероприятие для проверки даты
            var ev = await _context.Set<Event>()
                .FirstOrDefaultAsync(e => e.Id == request.EventId, ct);

            if (ev == null)
                throw new EntityNotFoundException(nameof(Event), request.EventId);

            if (ev.StartDate <= _timeProvider.GetUtcNow())
                throw new BusinessRuleViolationException("Cannot book tickets for past events.");

            var ticketType = await _context.Set<TicketType>()
                .FirstOrDefaultAsync(tt => tt.Id == request.TicketTypeId && tt.EventId == request.EventId, ct);

            if (ticketType == null)
                throw new EntityNotFoundException(nameof(TicketType), request.TicketTypeId);

            if (!ticketType.TryReserve(request.Quantity))
                throw new BusinessRuleViolationException("Not enough tickets available");

            _context.Entry(ticketType).State = EntityState.Modified;

            var now = _timeProvider.GetUtcNow().UtcDateTime;

            var expiresAt = now.AddMinutes(10);
            var booking = new Booking(request.UserId, expiresAt, now);
            booking.AddItem(request.TicketTypeId, request.Quantity);

            _context.Set<Booking>().Add(booking);
            await _context.SaveChangesAsync(ct);

            return new CreateBookingResult(booking.Id, expiresAt);
        }, cancellationToken);
    }
}