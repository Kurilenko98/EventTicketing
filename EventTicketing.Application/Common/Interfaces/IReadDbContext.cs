namespace EventTicketing.Application.Common.Interfaces;

public interface IReadDbContext
{
    IQueryable<T> Set<T>() where T : class;
}