using MediatR;

namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Marks a query whose result should be stored in the distributed cache.
/// </summary>
/// <typeparam name="TResponse">The type of the query result.</typeparam>
public interface ICachedQuery<TResponse> : IRequest<TResponse>
{
    /// <summary>
    /// The key under which the result will be cached.
    /// </summary>
    string CacheKey { get; }

    /// <summary>
    /// Optional cache expiration. If <c>null</c>, the infrastructure default is used.
    /// </summary>
    TimeSpan? Expiration { get; }

    /// <summary>
    /// When <c>true</c>, the cache layer is bypassed and the query always
    /// executes against the database.
    /// </summary>
    bool BypassCache { get; }
}