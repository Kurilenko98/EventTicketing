using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Events;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventTicketing.Application.Features.Bookings.Commands;

public class CreateBookingCommandHandler : IRequestHandler<CreateBookingCommand, CreateBookingResult>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly IMediator _mediator;

    public CreateBookingCommandHandler(IApplicationDbContext context, TimeProvider timeProvider, IMediator mediator)
    {
        _context = context;
        _timeProvider = timeProvider;
        _mediator = mediator;
    }

    public async Task<CreateBookingResult> Handle(CreateBookingCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
            .FirstOrDefaultAsync(e => e.Id == request.EventId, cancellationToken);

        if (ev == null)
            throw new EntityNotFoundException(nameof(Event), request.EventId);

        if (ev.StartDate <= _timeProvider.GetUtcNow())
            throw new BusinessRuleViolationException("Cannot book tickets for past events.");

        var ticketType = await _context.Set<TicketType>()
            .FromSqlRaw(@"SELECT ""Id"", ""Name"", ""Price"", ""Quantity"", ""Remaining"", ""EventId"", xmin 
                          FROM public.""TicketTypes"" WHERE ""Id"" = @id FOR UPDATE",
                new NpgsqlParameter("id", request.TicketTypeId))
            .FirstOrDefaultAsync(cancellationToken);

        if (ticketType == null)
            throw new EntityNotFoundException(nameof(TicketType), request.TicketTypeId);

        if (!ticketType.TryReserve(request.Quantity))
            throw new BusinessRuleViolationException("Not enough tickets available");

        var booking = new Booking(request.UserId, _timeProvider);
        booking.AddItem(request.TicketTypeId, request.Quantity);

        _context.Set<Booking>().Add(booking);
        await _context.SaveChangesAsync(cancellationToken);

        await _mediator.Publish(new EventCapacityChangedEvent(request.EventId), cancellationToken);

        return new CreateBookingResult(booking.Id, booking.ExpiresAt);
    }
}