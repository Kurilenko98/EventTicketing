namespace EventTicketing.Application.Common.Constants;

public static class CacheConstants
{
    public static readonly TimeSpan EventsListExpiration = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan EventDetailExpiration = TimeSpan.FromMinutes(10);
    public const string EventsListKeyPrefix = "events:list";
    public const string EventDetailKeyPrefix = "events:detail";
    public const string EventsListVersionKey = "events:list:version";
}