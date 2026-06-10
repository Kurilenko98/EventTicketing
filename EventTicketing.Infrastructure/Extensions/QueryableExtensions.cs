using EventTicketing.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Extensions;

/// <summary>
/// Extension methods for <see cref="IQueryable{T}"/> to support pagination.
/// </summary>
public static class QueryableExtensions
{
    /// <summary>
    /// Converts a query into a <see cref="PaginatedList{T}"/> by counting total items
    /// and taking the requested page.
    /// </summary>
    public static async Task<PaginatedList<T>> ToPaginatedListAsync<T>(
        this IQueryable<T> source,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (pageNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(pageNumber), pageNumber, "Page number must be >= 1.");
        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Page size must be >= 1.");

        var count = await source.CountAsync(cancellationToken);
        var items = await source
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PaginatedList<T>(items, count, pageNumber, pageSize);
    }
}