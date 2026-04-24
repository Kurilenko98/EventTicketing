using EventTicketing.Application.Common.Behaviors;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Moq;
using Xunit;

namespace EventTicketing.Application.UnitTests.Common;

public class ValidationBehaviorTests
{
    [Fact]
    public async Task Should_ThrowValidationException_WhenErrorsExist()
    {
        // Arrange
        var validators = new List<IValidator<TestRequest>> { new TestRequestValidator() };
        var behavior = new ValidationBehavior<TestRequest, TestResponse>(validators);
        var request = new TestRequest { Value = -1 };
        RequestHandlerDelegate<TestResponse> next = () => Task.FromResult(new TestResponse());

        // Act
        Func<Task> act = async () => await behavior.Handle(request, next, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Should_CallNext_WhenNoErrors()
    {
        var validators = new List<IValidator<TestRequest>>();
        var behavior = new ValidationBehavior<TestRequest, TestResponse>(validators);
        var request = new TestRequest { Value = 0 };
        bool nextCalled = false;
        RequestHandlerDelegate<TestResponse> next = () => { nextCalled = true; return Task.FromResult(new TestResponse()); };

        await behavior.Handle(request, next, CancellationToken.None);

        nextCalled.Should().BeTrue();
    }

    public record TestRequest : IRequest<TestResponse>
    {
        public int Value { get; init; }
    }
    public record TestResponse();

    public class TestRequestValidator : AbstractValidator<TestRequest>
    {
        public TestRequestValidator()
        {
            RuleFor(x => x.Value).GreaterThanOrEqualTo(0);
        }
    }
}