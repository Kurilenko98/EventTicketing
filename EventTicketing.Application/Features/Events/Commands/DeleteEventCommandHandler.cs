using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

public class DeleteEventCommandHandler : IRequestHandler<DeleteEventCommand, Unit>
{
    private readonly IEventRepository _eventRepo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUserService;

    public DeleteEventCommandHandler(
        IEventRepository eventRepo,
        IUnitOfWork uow,
        ICurrentUserService currentUserService)
    {
        _eventRepo = eventRepo;
        _uow = uow;
        _currentUserService = currentUserService;
    }

    public async Task<Unit> Handle(DeleteEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _eventRepo.GetByIdAsync(request.Id, cancellationToken);
        if (ev is null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        ev.EnsureCanBeModifiedBy(
            _currentUserService.GetRequiredUserId(),
            _currentUserService.IsInRole(Roles.Admin));

        var hasBookings = await _eventRepo.HasBookingsAsync(request.Id, cancellationToken);
        if (hasBookings)
            throw new BusinessRuleViolationException("Cannot delete an event that already has bookings.");

        _eventRepo.Remove(ev);
        await _uow.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}