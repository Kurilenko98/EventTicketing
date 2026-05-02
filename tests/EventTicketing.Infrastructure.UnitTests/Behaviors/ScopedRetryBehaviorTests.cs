using EventTicketing.Application.Common.Behaviors;
using EventTicketing.Infrastructure.Behaviors;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace EventTicketing.Infrastructure.UnitTests.Behaviors;

public class ScopedRetryBehaviorTests
{
    private static Mock<IServiceScopeFactory> CreateMockScopeFactory(IRequestHandler<TestCommand, Unit> handler)
    {
        var mockScopeFactory = new Mock<IServiceScopeFactory>();
        var mockScope = new Mock<IServiceScope>();
        var mockServiceProvider = new Mock<IServiceProvider>();

        mockScopeFactory.Setup(f => f.CreateScope()).Returns(mockScope.Object);
        mockScope.Setup(s => s.ServiceProvider).Returns(mockServiceProvider.Object);
        mockServiceProvider
            .Setup(sp => sp.GetService(typeof(IRequestHandler<TestCommand, Unit>)))
            .Returns(handler);

        return mockScopeFactory;
    }

    [Fact]
    public async Task Handle_WhenConcurrencyException_CreatesNewScopeAndRetriesOnce()
    {
        var handlerMock = new Mock<IRequestHandler<TestCommand, Unit>>();
        handlerMock.Setup(h => h.Handle(It.IsAny<TestCommand>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(Unit.Value);

        var mockScopeFactory = CreateMockScopeFactory(handlerMock.Object);
        var behavior = new ScopedRetryBehavior<TestCommand, Unit>(mockScopeFactory.Object);

        var command = new TestCommand();
        int callCount = 0;
        RequestHandlerDelegate<Unit> next = () =>
        {
            callCount++;
            if (callCount == 1)
                throw new DbUpdateConcurrencyException("concurrency");
            return Task.FromResult(Unit.Value);
        };

        await behavior.Handle(command, next, CancellationToken.None);

        Assert.Equal(1, callCount);
        // Проверка ссылочной идентичности: повторная попытка должна использовать тот же экземпляр
        handlerMock.Verify(h => h.Handle(
            It.Is<TestCommand>(c => ReferenceEquals(c, command)),
            It.IsAny<CancellationToken>()),
            Times.Once);
        mockScopeFactory.Verify(f => f.CreateScope(), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenMaxRetriesExceeded_ThrowsException()
    {
        var handlerMock = new Mock<IRequestHandler<TestCommand, Unit>>();
        handlerMock.Setup(h => h.Handle(It.IsAny<TestCommand>(), It.IsAny<CancellationToken>()))
                   .ThrowsAsync(new DbUpdateConcurrencyException("concurrency"));

        var mockScopeFactory = CreateMockScopeFactory(handlerMock.Object);
        var behavior = new ScopedRetryBehavior<TestCommand, Unit>(mockScopeFactory.Object);

        var command = new TestCommand();
        RequestHandlerDelegate<Unit> next = () => throw new DbUpdateConcurrencyException("concurrency");

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            behavior.Handle(command, next, CancellationToken.None));

        handlerMock.Verify(h => h.Handle(
            It.Is<TestCommand>(c => ReferenceEquals(c, command)),
            It.IsAny<CancellationToken>()),
            Times.Exactly(4));
        mockScopeFactory.Verify(f => f.CreateScope(), Times.Exactly(4));
    }
}

public record TestCommand : IRequest<Unit>, IConcurrentCommand { }