using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using EventTicketing.Application.Common.Constants;

namespace EventTicketing.Application.Features.Events.Commands;

public class DeleteEventCommandHandler : IRequestHandler<DeleteEventCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService _cacheService;

    public DeleteEventCommandHandler(IApplicationDbContext context, ICacheService cacheService)
    {
        _context = context;
        _cacheService = cacheService;
    }

    public async Task Handle(DeleteEventCommand request, CancellationToken cancellationToken)
    {
        var ev = await _context.Set<Event>()
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (ev == null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        _context.Set<Event>().Remove(ev);
        await _context.SaveChangesAsync(cancellationToken);

        await _cacheService.RemoveAsync($"{CacheConstants.EventDetailKeyPrefix}:{request.Id}", cancellationToken);
        await _cacheService.RemoveByPatternAsync($"{CacheConstants.EventsListKeyPrefix}:*", cancellationToken);
    }
}