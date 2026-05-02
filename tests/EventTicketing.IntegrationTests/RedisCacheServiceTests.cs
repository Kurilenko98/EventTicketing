using EventTicketing.Application.Common.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventTicketing.IntegrationTests;

public class RedisCacheServiceTests : IntegrationTestBase
{
    public RedisCacheServiceTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task SetGetAndInvalidateByTag_ShouldWorkCorrectly()
    {
        var cache = Services.GetRequiredService<ICacheService>();
        var key1 = "test:1";
        var key2 = "test:2";
        var tag = "test:tag";

        var value1 = new TestDto { Name = "Value1" };
        var value2 = new TestDto { Name = "Value2" };

        await cache.SetAsync(key1, value1, TimeSpan.FromMinutes(5));
        await cache.SetAsync(key2, value2, TimeSpan.FromMinutes(5));

        await cache.AddToTagSetAsync(tag, key1);
        await cache.AddToTagSetAsync(tag, key2);

        var retrieved1 = await cache.GetAsync<TestDto>(key1);
        retrieved1.Should().BeEquivalentTo(value1);

        var retrieved2 = await cache.GetAsync<TestDto>(key2);
        retrieved2.Should().BeEquivalentTo(value2);

        await cache.InvalidateTagAsync(tag);

        (await cache.GetAsync<TestDto>(key1)).Should().BeNull();
        (await cache.GetAsync<TestDto>(key2)).Should().BeNull();
    }

    private record TestDto { public string Name { get; init; } = default!; }
}