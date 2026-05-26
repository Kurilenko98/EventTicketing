using EventTicketing.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace EventTicketing.Infrastructure.Persistence;

public class ReadDbContext : IReadDbContext
{
    private readonly AppDbContext _context;

    public ReadDbContext(AppDbContext context) => _context = context;

    public IQueryable<T> Set<T>() where T : class => _context.Set<T>().AsNoTracking();
}