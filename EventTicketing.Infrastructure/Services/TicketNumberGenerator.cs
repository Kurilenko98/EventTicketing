using EventTicketing.Application.Common.Interfaces;
using System.Security.Cryptography;

namespace EventTicketing.Infrastructure.Services;

/// <summary>
/// Generates unique ticket numbers using a prefix, timestamp, and cryptographically
/// random hex string.
/// </summary>
public class TicketNumberGenerator : ITicketNumberGenerator
{
    private readonly TimeProvider _timeProvider;
    private const string Prefix = "TCK";
    private const int RandomLength = 12;

    /// <summary>
    /// Initializes a new instance with the time provider.
    /// </summary>
    public TicketNumberGenerator(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public string Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(RandomLength);
        var hex = Convert.ToHexString(bytes);
        return $"{Prefix}-{_timeProvider.GetUtcNow():yyyyMMddHHmmss}-{hex}";
    }
}