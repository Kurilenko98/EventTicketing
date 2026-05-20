using EventTicketing.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Moq;
using System.Linq.Expressions;

namespace EventTicketing.Application.UnitTests.Helpers;

public static class MockDbSetExtensions
{
    /// <summary>
    /// Configures a mock IApplicationDbContext to return an async queryable
    /// for a given IQueryable method (Set<T> or Query<T>).
    /// </summary>
    public static void SetupAsyncQueryable<TEntity>(
        this Mock<IApplicationDbContext> contextMock,
        Expression<Func<IApplicationDbContext, IQueryable<TEntity>>> expression,
        IEnumerable<TEntity> source) where TEntity : class
    {
        var asyncEnumerable = new TestAsyncEnumerable<TEntity>(source.AsQueryable());
        // IApplicationDbContext.Set<T>() возвращает IQueryable<T>
        contextMock.Setup(expression).Returns(asyncEnumerable);
    }
}