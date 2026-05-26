using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Entities;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

public class CreateEventCommandHandler : IRequestHandler<CreateEventCommand, Guid>
{
    private readonly IEventRepository _eventRepo;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _timeProvider;

    public CreateEventCommandHandler(
        IEventRepository eventRepo,
        IUnitOfWork uow,
        TimeProvider timeProvider)
    {
        _eventRepo = eventRepo;
        _uow = uow;
        _timeProvider = timeProvider;
    }

    public async Task<Guid> Handle(CreateEventCommand request, CancellationToken cancellationToken)
    {
        var ev = new Event(request.Title, request.Description, request.StartDate, request.EndDate,
                           request.Location, request.OrganizerId, _timeProvider.GetUtcNow());

        foreach (var ttInput in request.TicketTypes)
        {
            ev.AddTicketType(ttInput.Name, ttInput.Price, ttInput.Quantity);
        }

        _eventRepo.Add(ev);
        await _uow.SaveChangesAsync(cancellationToken);
        return ev.Id;
    }
}