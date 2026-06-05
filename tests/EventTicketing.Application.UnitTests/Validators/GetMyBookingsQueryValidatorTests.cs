using EventTicketing.Application.Features.Bookings.Queries;
using EventTicketing.Application.Features.Bookings.Validation;
using FluentAssertions;

namespace EventTicketing.Application.UnitTests.Validators;

public class GetMyBookingsQueryValidatorTests
{
    private readonly GetMyBookingsQueryValidator _validator = new();

    [Fact]
    public void Should_BeValid_WithDefaultPagination()
    {
        var query = new GetMyBookingsQuery(Guid.NewGuid());
        var result = _validator.Validate(query);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 20, "PageNumber")]
    [InlineData(1, 0, "PageSize")]
    [InlineData(1, 101, "PageSize")]
    public void Should_HaveError_WithInvalidPagination(int page, int size, string expectedErrorProperty)
    {
        var query = new GetMyBookingsQuery(Guid.NewGuid(), page, size);
        var result = _validator.Validate(query);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == expectedErrorProperty);
    }
}