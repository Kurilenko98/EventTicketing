using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Infrastructure.Behaviors;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace EventTicketing.Infrastructure.UnitTests.Behaviors;

public class ScopedRetryBehaviorTests
{
    private readonly Mock<IChangeTrackerCleaner> _cleanerMock;
    private readonly Mock<ILogger<ScopedRetryBehavior<TestCommand, Unit>>> _loggerMock;
    private readonly ScopedRetryBehavior<TestCommand, Unit> _behavior;

    public ScopedRetryBehaviorTests()
    {
        _cleanerMock = new Mock<IChangeTrackerCleaner>();
        _loggerMock = new Mock<ILogger<ScopedRetryBehavior<TestCommand, Unit>>>();
        _behavior = new ScopedRetryBehavior<TestCommand, Unit>(_cleanerMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task Handle_WhenConcurrencyExceptionOccurs_RetriesAndClearsTracker()
    {
        int callCount = 0;
        var command = new TestCommand();

        RequestHandlerDelegate<Unit> next = () =>
        {
            callCount++;
            if (callCount == 1)
                throw new DbUpdateConcurrencyException("Concurrency conflict");
            return Task.FromResult(Unit.Value);
        };

        await _behavior.Handle(command, next, CancellationToken.None);

        Assert.Equal(2, callCount);
        _cleanerMock.Verify(c => c.Clear(), Times.Once);
        _loggerMock.Verify(
            x => x.Log(LogLevel.Warning, It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Concurrency conflict")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenAllRetriesFail_ThrowsOriginalException()
    {
        RequestHandlerDelegate<Unit> next = () => throw new DbUpdateConcurrencyException("Final conflict");

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            _behavior.Handle(new TestCommand(), next, CancellationToken.None));

        _cleanerMock.Verify(c => c.Clear(), Times.Exactly(3));
    }

    public record TestCommand : IRequest<Unit>, IConcurrentCommand { }
}