using MediatR;

namespace EventTicketing.Application.Common.Interfaces;

public interface ICachedQuery<TResponse> : IRequest<TResponse>
{
    string CacheKey { get; }
    TimeSpan? Expiration { get; }
    bool BypassCache { get; }
}