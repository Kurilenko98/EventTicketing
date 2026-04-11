using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Application.Features.Events.Commands;

public class UpdateEventCommandHandler : IRequestHandler<UpdateEventCommand>
{
    private readonly IApplicationDbContext _context;

    public UpdateEventCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
            .Include(e => e.TicketTypes)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (ev == null)
            throw new KeyNotFoundException($"Event with ID {request.Id} not found.");

        // Вместо рефлексии:
        ev.UpdateDetails(
            request.Title,
            request.Description,
            request.StartDate,
            request.EndDate,
            request.Location);

        // Удаляем старые типы билетов
        _context.Set<TicketType>().RemoveRange(ev.TicketTypes);

        // Добавляем новые
        foreach (var ttInput in request.TicketTypes)
        {
            var ticketType = new TicketType(ttInput.Name, ttInput.Price, ttInput.Quantity, ev.Id);
            _context.Set<TicketType>().Add(ticketType);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}