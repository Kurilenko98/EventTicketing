using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using EventTicketing.Application.Common.Constants;

namespace EventTicketing.Application.Features.Events.Queries;

public class GetEventByIdQueryHandler : IRequestHandler<GetEventByIdQuery, EventDetailDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService _cacheService;

    public GetEventByIdQueryHandler(IApplicationDbContext context, ICacheService cacheService)
    {
        _context = context;
        _cacheService = cacheService;
    }

    public async Task<EventDetailDto> Handle(GetEventByIdQuery request, CancellationToken cancellationToken)
    {
        var cacheKey = $"{CacheConstants.EventDetailKeyPrefix}:{request.Id}";

        var cached = await _cacheService.GetAsync<EventDetailDto>(cacheKey, cancellationToken);
        if (cached != null)
            return cached;

        var ev = await _context.Set<Event>()
            .Include(e => e.TicketTypes)
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (ev == null)
            throw new EntityNotFoundException(nameof(Event), request.Id);

        var result = new EventDetailDto(
            ev.Id,
            ev.Title,
            ev.Description,
            ev.StartDate,
            ev.EndDate,
            ev.Location,
            ev.TicketTypes.Select(tt => new TicketTypeDetailDto(tt.Id, tt.Name, tt.Price, tt.Quantity, tt.Remaining)).ToList()
        );

        await _cacheService.SetAsync(cacheKey, result, CacheConstants.EventDetailExpiration, cancellationToken);
        await _cacheService.AddToTagSetAsync($"events:{request.Id}", cacheKey, cancellationToken);

        return result;
    }
}