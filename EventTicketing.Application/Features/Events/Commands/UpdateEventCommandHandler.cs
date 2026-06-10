using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Common;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

/// <summary>
/// Handles updates to an event's details and ticket types. Enforces that
/// ticket types with existing bookings cannot be deleted or have their price
/// changed.
/// </summary>
public class UpdateEventCommandHandler : IRequestHandler<UpdateEventCommand, Unit>
{
    private readonly IEventRepository _eventRepo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUserService;

    /// <summary>
    /// Initializes the handler with required dependencies.
    /// </summary>
    public UpdateEventCommandHandler(
        IEventRepository eventRepo,
        IUnitOfWork uow,
        ICurrentUserService currentUserService)
    {
        _eventRepo = eventRepo ?? throw new ArgumentNullException(nameof(eventRepo));
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    /// <summary>
    /// Loads the event, checks authorization, identifies ticket types to remove,
    /// validates that removed types have no bookings, then delegates to the
    /// aggregate methods for updating details and ticket types.
    /// </summary>
    public async Task<Unit> Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _eventRepo.GetByIdWithTicketTypesAsync(request.Id, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Event), request.Id);

        ev.EnsureCanBeModifiedBy(
            _currentUserService.GetRequiredUserId(),
            _currentUserService.IsInRole(Roles.Admin));

        var inputIds = request.TicketTypes.Where(t => t.Id.HasValue).Select(t => t.Id!.Value).ToHashSet();
        var removedIds = ev.TicketTypes.Where(tt => !inputIds.Contains(tt.Id)).Select(tt => tt.Id).ToList();

        if (removedIds.Any())
        {
            var hasBookings = await _eventRepo.AnyTicketTypeHasBookingsAsync(removedIds, cancellationToken);
            if (hasBookings)
                throw new BusinessRuleViolationException(
                    "Cannot delete ticket types that have existing bookings. Consider updating them instead.");
        }

        ev.UpdateDetails(request.Title, request.Description, request.StartDate, request.EndDate, request.Location);

        var ticketTypeInfos = request.TicketTypes
            .Select(t => new TicketTypeInfo(t.Id, t.Name, t.Price, t.Quantity))
            .ToList();

        ev.UpdateTicketTypes(ticketTypeInfos);

        await _uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}