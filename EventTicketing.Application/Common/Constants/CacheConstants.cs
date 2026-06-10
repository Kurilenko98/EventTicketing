namespace EventTicketing.Application.Common.Constants;

/// <summary>
/// Centralised cache expiration values and key prefixes used by the
/// distributed caching layer.
/// </summary>
public static class CacheConstants
{
    /// <summary>
    /// Expiration for the paginated events list cache.
    /// </summary>
    public static readonly TimeSpan EventsListExpiration = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Expiration for a single event detail cache entry.
    /// </summary>
    public static readonly TimeSpan EventDetailExpiration = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Key prefix used to construct cache keys for event list entries.
    /// </summary>
    public const string EventsListKeyPrefix = "events:list";

    /// <summary>
    /// Key prefix used to construct cache keys for event detail entries.
    /// </summary>
    public const string EventDetailKeyPrefix = "events:detail";

    /// <summary>
    /// Key of the monotonic version counter that invalidates all event list
    /// cache entries at once.
    /// </summary>
    public const string EventsListVersionKey = "events:list:version";
}