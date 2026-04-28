using System;
using System.Security.Cryptography;

namespace EventTicketing.Domain.Common;

public static class TicketNumberGenerator
{
    private const string Prefix = "TCK";
    private const int RandomLength = 12;

    public static string Generate(DateTimeOffset timestamp)
    {
        var bytes = RandomNumberGenerator.GetBytes(RandomLength);
        var hex = Convert.ToHexString(bytes);
        return $"{Prefix}-{timestamp:yyyyMMddHHmmss}-{hex}";
    }
}