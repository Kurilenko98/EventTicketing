// EventTicketing.Application/Features/Events/Commands/DeleteEventCommandHandler.cs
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
        _eventRepo = eventRepo ?? throw new ArgumentNullException(nameof(eventRepo));
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
    }

    public async Task<Unit> Handle(DeleteEventCommand request, CancellationToken cancellationToken)
    {
        // Загружаем агрегат с коллекцией типов билетов
        var ev = await _eventRepo.GetByIdWithTicketTypesAsync(request.Id, cancellationToken);
        if (ev is null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        ev.EnsureCanBeModifiedBy(
            _currentUserService.GetRequiredUserId(),
            _currentUserService.IsInRole(Roles.Admin));

        // Бизнес-валидация: нельзя удалить мероприятие, если есть связанные бронирования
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

        ev.Delete(); // генерирует EventDeletedEvent

        _eventRepo.Remove(ev);
        await _uow.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}