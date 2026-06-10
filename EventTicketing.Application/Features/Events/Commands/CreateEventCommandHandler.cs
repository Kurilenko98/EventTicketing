using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Entities;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

/// <summary>
/// Handles the creation of a new event along with its ticket types.
/// </summary>
public class CreateEventCommandHandler : IRequestHandler<CreateEventCommand, Guid>
{
    private readonly IEventRepository _eventRepo;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes the handler with required dependencies.
    /// </summary>
    public CreateEventCommandHandler(
        IEventRepository eventRepo,
        IUnitOfWork uow,
        TimeProvider timeProvider)
    {
        _eventRepo = eventRepo;
        _uow = uow;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Creates an <see cref="Event"/> aggregate, adds the specified ticket types,
    /// persists it, and returns the new event's ID.
    /// </summary>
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