using EventTicketing.Application.Features.Events.Queries;
using EventTicketing.Application.Features.Events.Validation;
using FluentAssertions;
using Xunit;

namespace EventTicketing.Application.UnitTests.Validators;

public class GetEventsQueryValidatorTests
{
    private readonly GetEventsQueryValidator _validator = new();

    [Theory]
    [InlineData(0, 10, "Page number must be greater than or equal to 1.")]
    [InlineData(1, 0, "Page size must be between 1 and 100.")]
    [InlineData(1, 101, "Page size must be between 1 and 100.")]
    public void Should_HaveError_WithInvalidPaging(int page, int size, string expectedError)
    {
        var query = new GetEventsQuery(page, size);
        var result = _validator.Validate(query);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage == expectedError);
    }
}