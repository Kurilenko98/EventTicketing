using EventTicketing.Application.Common.Models;
using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Infrastructure.Extensions;
using EventTicketing.Infrastructure.Options;
using EventTicketing.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NpgsqlTypes;

namespace EventTicketing.Infrastructure.Queries;

/// <summary>
/// Handles the <see cref="GetEventsQuery"/> by applying filters, full-text
/// search, location search with trigrams, and pagination.
/// </summary>
public sealed class GetEventsQueryHandler : IRequestHandler<GetEventsQuery, PaginatedList<EventDto>>
{
    private readonly AppDbContext _context;
    private readonly SearchOptions _searchOptions;

    /// <summary>
    /// Initializes a new instance with the database context and search options.
    /// </summary>
    public GetEventsQueryHandler(AppDbContext context, IOptions<SearchOptions> searchOptions)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _searchOptions = searchOptions?.Value ?? throw new ArgumentNullException(nameof(searchOptions));
    }

    /// <inheritdoc/>
    public async Task<PaginatedList<EventDto>> Handle(GetEventsQuery request, CancellationToken ct)
    {
        var query = _context.Events.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var tsQuery = EF.Functions.PlainToTsQuery(_searchOptions.TextSearchConfig, request.SearchTerm);
            query = query.Where(e => EF.Property<NpgsqlTsVector>(e, "SearchVector")!.Matches(tsQuery));
        }

        if (request.FromDate.HasValue)
            query = query.Where(e => e.StartDate >= request.FromDate.Value);

        if (request.ToDate.HasValue)
            query = query.Where(e => e.StartDate <= request.ToDate.Value);

        if (!string.IsNullOrWhiteSpace(request.Location))
        {
            // Escape wildcard characters to prevent unintended pattern matching.
            var escaped = request.Location
                .Replace(@"\", @"\\")
                .Replace("%", @"\%")
                .Replace("_", @"\_");
            query = query.Where(e => EF.Functions.ILike(e.Location, $"%{escaped}%", @"\"));
        }

        query = query.OrderBy(e => e.StartDate);

        var projected = query.Select(e => new EventDto(
            e.Id,
            e.Title,
            e.Description,
            e.StartDate,
            e.EndDate,
            e.Location,
            e.TicketTypes.Select(tt => new TicketTypeDto(tt.Id, tt.Name, tt.Price, tt.Remaining)).ToList()
        ));

        return await projected.ToPaginatedListAsync(request.PageNumber, request.PageSize, ct);
    }
}