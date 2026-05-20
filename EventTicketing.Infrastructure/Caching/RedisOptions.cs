namespace EventTicketing.Infrastructure.Caching;

public class RedisOptions
{
    public const string SectionName = "Redis";
    public string InstanceName { get; set; } = "EventTicketing_";
}