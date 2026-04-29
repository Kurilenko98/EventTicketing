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
    private static Mock<IServiceScopeFactory> CreateMockScopeFactory(Mock<ISender>? customSender = null)
    {
        var mockScopeFactory = new Mock<IServiceScopeFactory>();
        var mockScope = new Mock<IServiceScope>();
        var mockServiceProvider = new Mock<IServiceProvider>();

        customSender ??= new Mock<ISender>();

        mockScopeFactory.Setup(f => f.CreateScope()).Returns(mockScope.Object);
        mockScope.Setup(s => s.ServiceProvider).Returns(mockServiceProvider.Object);
        mockServiceProvider.Setup(sp => sp.GetService(typeof(ISender))).Returns(customSender.Object);

        return mockScopeFactory;
    }

    [Fact]
    public async Task Handle_WhenConcurrencyException_CreatesNewScopeAndRetriesOnce()
    {
        var mockScopeFactory = CreateMockScopeFactory();
        var behavior = new ScopedRetryBehavior<TestCommand, Unit>(mockScopeFactory.Object);

        int callCount = 0;
        RequestHandlerDelegate<Unit> next = () =>
        {
            callCount++;
            if (callCount == 1)
                throw new DbUpdateConcurrencyException("concurrency");
            return Task.FromResult(Unit.Value);
        };

        await behavior.Handle(new TestCommand(), next, CancellationToken.None);

        Assert.Equal(1, callCount);   // оригинальный next вызван ровно 1 раз
        mockScopeFactory.Verify(f => f.CreateScope(), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenMaxRetriesExceeded_ThrowsException()
    {
        // Создаём мок Sender, который всегда выбрасывает DbUpdateConcurrencyException
        var mockSender = new Mock<ISender>();
        mockSender
            .Setup(s => s.Send(It.IsAny<TestCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateConcurrencyException("concurrency"));

        var mockScopeFactory = CreateMockScopeFactory(mockSender);
        var behavior = new ScopedRetryBehavior<TestCommand, Unit>(mockScopeFactory.Object);

        RequestHandlerDelegate<Unit> next = () => throw new DbUpdateConcurrencyException("concurrency");

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            behavior.Handle(new TestCommand(), next, CancellationToken.None));

        // Проверяем, что новых scope было создано ровно столько, сколько попыток (3)
        mockScopeFactory.Verify(f => f.CreateScope(), Times.Exactly(4));
    }
}

public record TestCommand : IRequest<Unit>, IConcurrentCommand { }