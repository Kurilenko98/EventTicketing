// EventTicketing.Infrastructure/Extensions/QueryableExtensions.cs
using EventTicketing.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Extensions;

public static class QueryableExtensions
{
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
//using EventTicketing.Application.Common.Models;
//using Microsoft.EntityFrameworkCore;

//namespace EventTicketing.Infrastructure.Extensions;

///// <summary>
///// Extensions for optimized query building on the read side.
///// </summary>
//public static class QueryableExtensions
//{
//    /// <summary>
//    /// Asynchronously transforms a data stream into a paginated list with strict bounds validation.
//    /// </summary>
//    public static async Task<PaginatedList<T>> ToPaginatedListAsync<T>(
//        this IQueryable<T> source,
//        int pageNumber,
//        int pageSize,
//        CancellationToken cancellationToken = default)
//    {
//        ArgumentNullException.ThrowIfNull(source);

//        if (pageNumber < 1)
//        {
//            throw new ArgumentOutOfRangeException(
//                nameof(pageNumber),
//                pageNumber,
//                "Page number cannot be less than 1.");
//        }

//        if (pageSize < 1)
//        {
//            throw new ArgumentOutOfRangeException(
//                nameof(pageSize),
//                pageSize,
//                "Page size cannot be less than 1.");
//        }

//        var count = await source.CountAsync(cancellationToken);

//        var items = await source
//            .Skip((pageNumber - 1) * pageSize)
//            .Take(pageSize)
//            .ToListAsync(cancellationToken);

//        return new PaginatedList<T>(items, count, pageNumber, pageSize);
//    }
//}