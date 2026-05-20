using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class CreateBookingCommandHandler : IRequestHandler<CreateBookingCommand, CreateBookingResult>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public CreateBookingCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<CreateBookingResult> Handle(CreateBookingCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);
        if (ev is null)
            throw new EntityNotFoundException(nameof(Event), request.EventId);

        if (ev.StartDate <= _timeProvider.GetUtcNow())
            throw new BusinessRuleViolationException("Cannot book tickets for past events.");

        // 1. Проверяем существование TicketType
        var ticketType = await _context.Set<TicketType>()
            .FirstOrDefaultAsync(tt => tt.Id == request.TicketTypeId, cancellationToken);
        if (ticketType is null)
            throw new EntityNotFoundException(nameof(TicketType), request.TicketTypeId);

        // 2. Проверяем бизнес-инвариант принадлежности к событию
        if (ticketType.EventId != request.EventId)
            throw new BusinessRuleViolationException("Ticket type does not belong to the specified event.");

        if (!ticketType.TryReserve(request.Quantity))
            throw new BusinessRuleViolationException("Not enough tickets available");

        var booking = new Booking(request.UserId, _timeProvider.GetUtcNow());
        booking.AddItem(request.TicketTypeId, request.Quantity);

        _context.Add(booking);
        await _context.SaveChangesAsync(cancellationToken);

        return new CreateBookingResult(booking.Id, booking.ExpiresAt);
    }
}