using EventTicketing.Application.Common.Models;
using EventTicketing.Application.UnitTests.Helpers;
using FluentAssertions;
using Xunit;

namespace EventTicketing.Application.UnitTests.Common;

public class PaginatedListTests
{
    [Fact]
    public async Task CreateAsync_ShouldReturnCorrectPage()
    {
        var data = Enumerable.Range(1, 20).Select(i => i.ToString());
        var queryable = new TestAsyncEnumerable<string>(data); // это IQueryable<string>

        var page = await PaginatedList<string>.CreateAsync(queryable, 2, 5);

        page.PageNumber.Should().Be(2);
        page.TotalPages.Should().Be(4);
        page.TotalCount.Should().Be(20);
        page.Items.Should().Equal("6", "7", "8", "9", "10");
        page.HasPreviousPage.Should().BeTrue();
        page.HasNextPage.Should().BeTrue();
    }
}