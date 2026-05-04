using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Infrastructure.Persistence;

namespace EventTicketing.Infrastructure.Services;

public class ChangeTrackerCleaner : IChangeTrackerCleaner
{
    private readonly AppDbContext _context;

    public ChangeTrackerCleaner(AppDbContext context) => _context = context;

    public void Clear() => _context.ChangeTracker.Clear();
}