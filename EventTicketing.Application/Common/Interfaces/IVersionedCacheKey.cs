namespace EventTicketing.Application.Common.Interfaces;

/// <summary>
/// Implemented by queries whose cache key depends on an external version
/// (e.g., a list version counter) so that all related entries can be
/// invalidated at once.
/// </summary>
public interface IVersionedCacheKey
{
    /// <summary>
    /// The base cache key without the version suffix.
    /// </summary>
    string GetBaseCacheKey();

    /// <summary>
    /// The key under which the current version is stored.
    /// </summary>
    string GetVersionKey();
}