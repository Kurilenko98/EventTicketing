using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

public class CreateEventCommandHandler : IRequestHandler<CreateEventCommand, Guid>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public CreateEventCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<Guid> Handle(CreateEventCommand request, CancellationToken cancellationToken)
    {
        if (request.OrganizerId == Guid.Empty)
            throw new ArgumentException("OrganizerId is required.");

        var ev = new Event(request.Title, request.Description, request.StartDate, request.EndDate,
                           request.Location, request.OrganizerId, _timeProvider.GetUtcNow().UtcDateTime);
        foreach (var ttInput in request.TicketTypes)
            ev.TicketTypes.Add(new TicketType(ttInput.Name, ttInput.Price, ttInput.Quantity, ev.Id));

        _context.Set<Event>().Add(ev);
        await _context.SaveChangesAsync(cancellationToken);
        return ev.Id;
    }
}