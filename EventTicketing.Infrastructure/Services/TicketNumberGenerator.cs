using EventTicketing.Application.Common.Interfaces;
using System.Security.Cryptography;

namespace EventTicketing.Infrastructure.Services;

public class TicketNumberGenerator : ITicketNumberGenerator
{
    private readonly TimeProvider _timeProvider;
    private const string Prefix = "TCK";
    private const int RandomLength = 12;

    public TicketNumberGenerator(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public string Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(RandomLength);
        var hex = Convert.ToHexString(bytes);
        return $"{Prefix}-{_timeProvider.GetUtcNow():yyyyMMddHHmmss}-{hex}";
    }
}