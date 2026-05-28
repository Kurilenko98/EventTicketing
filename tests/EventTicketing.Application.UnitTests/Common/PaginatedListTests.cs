// tests/EventTicketing.Application.UnitTests/Common/PaginatedListTests.cs
using EventTicketing.Application.Common.Models;
using FluentAssertions;

namespace EventTicketing.Application.UnitTests.Common;

public class PaginatedListTests
{
    [Fact]
    public void Constructor_ShouldSetPropertiesCorrectly()
    {
        var items = new List<string> { "6", "7", "8", "9", "10" };
        var page = new PaginatedList<string>(items, 20, 2, 5);

        page.PageNumber.Should().Be(2);
        page.TotalPages.Should().Be(4);
        page.TotalCount.Should().Be(20);
        page.Items.Should().Equal("6", "7", "8", "9", "10");
        page.HasPreviousPage.Should().BeTrue();
        page.HasNextPage.Should().BeTrue();
    }
}