namespace EventTicketing.Infrastructure.Caching;

/// <summary>
/// Redis connection and naming configuration.
/// </summary>
public class RedisOptions
{
    /// <summary>
    /// The configuration section name.
    /// </summary>
    public const string SectionName = "Redis";

    /// <summary>
    /// Prefix applied to all cache keys to avoid collisions.
    /// </summary>
    public string InstanceName { get; set; } = "EventTicketing_";
}