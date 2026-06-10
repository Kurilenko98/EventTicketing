using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

/// <summary>
/// Handles the deletion of an event. Requires organizer or admin role and
/// verifies that no bookings exist for any of its ticket types.
/// </summary>
public class DeleteEventCommandHandler : IRequestHandler<DeleteEventCommand, Unit>
{
    private readonly IEventRepository _eventRepo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUserService;

    /// <summary>
    /// Initializes the handler with required dependencies.
    /// </summary>
    public DeleteEventCommandHandler(
        IEventRepository eventRepo,
        IUnitOfWork uow,
        ICurrentUserService currentUserService)
    {
        _eventRepo = eventRepo ?? throw new ArgumentNullException(nameof(eventRepo));
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    /// <summary>
    /// Loads the event with its ticket types, checks authorization, validates
    /// that no ticket types have existing bookings, calls <c>Delete()</c> on
    /// the aggregate, and removes it.
    /// </summary>
    public async Task<Unit> Handle(DeleteEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _eventRepo.GetByIdWithTicketTypesAsync(request.Id, cancellationToken);
        if (ev is null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        ev.EnsureCanBeModifiedBy(
            _currentUserService.GetRequiredUserId(),
            _currentUserService.IsInRole(Roles.Admin));

        var ticketTypeIds = ev.TicketTypes.Select(tt => tt.Id).ToList();
        if (ticketTypeIds.Count > 0)
        {
            var hasBookings = await _eventRepo.AnyTicketTypeHasBookingsAsync(ticketTypeIds, cancellationToken);
            if (hasBookings)
            {
                throw new BusinessRuleViolationException(
                    "Cannot delete an event that has active or past bookings. Consider cancelling it instead.");
            }
        }

        ev.Delete();

        _eventRepo.Remove(ev);
        await _uow.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}