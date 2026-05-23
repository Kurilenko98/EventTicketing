using EventTicketing.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace EventTicketing.Infrastructure.UnitTests.Services;

public class TicketNumberGeneratorTests
{
    private readonly FakeTimeProvider _timeProvider = new(DateTimeOffset.UtcNow);
    private readonly TicketNumberGenerator _generator;

    public TicketNumberGeneratorTests() => _generator = new TicketNumberGenerator(_timeProvider);

    [Fact]
    public void Generate_ShouldStartWithPrefix()
    {
        _generator.Generate().Should().StartWith("TCK-");
    }

    [Fact]
    public void Generate_ShouldContainTimestamp()
    {
        var timestamp = _timeProvider.GetUtcNow().ToString("yyyyMMddHHmmss");
        _generator.Generate().Should().Contain(timestamp);
    }

    [Fact]
    public void Generate_ShouldProduceUniqueValues()
    {
        var numbers = Enumerable.Range(0, 100).Select(_ => _generator.Generate()).ToList();
        numbers.Should().OnlyHaveUniqueItems();
    }
}