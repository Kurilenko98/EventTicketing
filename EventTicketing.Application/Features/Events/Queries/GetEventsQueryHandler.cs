using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using EventTicketing.Application.Common.Constants;

namespace EventTicketing.Application.Features.Events.Queries;

public class GetEventsQueryHandler : IRequestHandler<GetEventsQuery, PaginatedList<EventDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService _cacheService;

    public GetEventsQueryHandler(IApplicationDbContext context, ICacheService cacheService)
    {
        _context = context;
        _cacheService = cacheService;
    }

    public async Task<PaginatedList<EventDto>> Handle(GetEventsQuery request, CancellationToken cancellationToken)
    {
        // Формируем ключ кэша на основе параметров запроса
        var cacheKey = $"{CacheConstants.EventsListKeyPrefix}:{request.PageNumber}:{request.PageSize}:{request.SearchTerm ?? "null"}:{request.FromDate?.ToString("yyyyMMdd") ?? "null"}:{request.ToDate?.ToString("yyyyMMdd") ?? "null"}:{request.Location ?? "null"}";

        // Проверяем кэш
        var cached = await _cacheService.GetAsync<PaginatedList<EventDto>>(cacheKey, cancellationToken);
        if (cached != null)
            return cached;

        var query = _context.Set<Event>()
            .Include(e => e.TicketTypes)
            .AsNoTracking()
            .AsQueryable();

        // Применяем фильтры
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.ToLower();
            query = query.Where(e => e.Title.ToLower().Contains(term) ||
                                     e.Description.ToLower().Contains(term));
        }

        if (request.FromDate.HasValue)
            query = query.Where(e => e.StartDate >= request.FromDate.Value);
        if (request.ToDate.HasValue)
            query = query.Where(e => e.StartDate <= request.ToDate.Value);
        if (!string.IsNullOrWhiteSpace(request.Location))
        {
            var location = request.Location.ToLower();
            query = query.Where(e => e.Location.ToLower().Contains(location));
        }

        query = query.OrderBy(e => e.StartDate);

        var projectedQuery = query.Select(e => new EventDto(
            e.Id,
            e.Title,
            e.Description,
            e.StartDate,
            e.EndDate,
            e.Location,
            e.TicketTypes.Select(tt => new TicketTypeDto(tt.Id, tt.Name, tt.Price, tt.Remaining)).ToList()
        ));

        var result = await PaginatedList<EventDto>.CreateAsync(projectedQuery, request.PageNumber, request.PageSize, cancellationToken);

        // Сохраняем в кэш
        await _cacheService.SetAsync(cacheKey, result, CacheConstants.EventsListExpiration, cancellationToken);
        await _cacheService.AddToTagSetAsync("events:list", cacheKey, cancellationToken);

        return result;
    }
}