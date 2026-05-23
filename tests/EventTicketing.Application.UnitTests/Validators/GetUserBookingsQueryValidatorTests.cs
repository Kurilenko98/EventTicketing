using EventTicketing.Application.Features.Bookings.Queries;
using FluentAssertions;
using Xunit;

namespace EventTicketing.Application.UnitTests.Validators;

public class GetUserBookingsQueryValidatorTests
{
    private readonly GetUserBookingsQueryValidator _validator = new();

    [Fact]
    public void Should_BeValid_WithDefaultPagination()
    {
        var query = new GetUserBookingsQuery(Guid.NewGuid());
        var result = _validator.Validate(query);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 20, "Page number must be greater than or equal to 1.")]
    [InlineData(1, 0, "Page size must be between 1 and 100.")]
    [InlineData(1, 101, "Page size must be between 1 and 100.")]
    public void Should_HaveError_WithInvalidPagination(int page, int size, string expectedError)
    {
        var query = new GetUserBookingsQuery(Guid.NewGuid(), page, size);
        var result = _validator.Validate(query);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage == expectedError);
    }
}