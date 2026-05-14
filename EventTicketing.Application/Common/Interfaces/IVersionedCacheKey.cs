namespace EventTicketing.Application.Common.Interfaces;

public interface IVersionedCacheKey
{
    string GetBaseCacheKey();
    string GetVersionKey();
}