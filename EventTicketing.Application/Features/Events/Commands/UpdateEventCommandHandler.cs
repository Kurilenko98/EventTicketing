// EventTicketing.Application/Features/Events/Commands/UpdateEventCommandHandler.cs
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Interfaces.Repositories;
using EventTicketing.Domain.Common;
using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;

namespace EventTicketing.Application.Features.Events.Commands;

public class UpdateEventCommandHandler : IRequestHandler<UpdateEventCommand, Unit>
{
    private readonly IEventRepository _eventRepo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUserService;
    private readonly ICacheService _cacheService;

    public UpdateEventCommandHandler(
        IEventRepository eventRepo,
        IUnitOfWork uow,
        ICurrentUserService currentUserService,
        ICacheService cacheService)
    {
        _eventRepo = eventRepo;
        _uow = uow;
        _currentUserService = currentUserService;
        _cacheService = cacheService;
    }

    public async Task<Unit> Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _eventRepo.GetByIdWithTicketTypesAsync(request.Id, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Event), request.Id);

        ev.EnsureCanBeModifiedBy(
            _currentUserService.GetRequiredUserId(),
            _currentUserService.IsInRole(Roles.Admin));

        // Вычисляем ID для удаления ДО мутации агрегата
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

        //// Синхронная инвалидация кэша, чтобы тесты немедленно видели изменения
        //await _cacheService.RemoveAsync($"events:detail:{ev.Id}", cancellationToken);
        //await _cacheService.RemoveAsync($"events:list:*", cancellationToken); // упрощённый сброс списка
        return Unit.Value;
    }
}