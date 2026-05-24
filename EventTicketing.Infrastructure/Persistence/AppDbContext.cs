using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Domain.Common;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Identity;
using EventTicketing.Infrastructure.Outbox;
using EventTicketing.Infrastructure.Persistence.Outbox;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>, IApplicationDbContext
{
    private readonly TimeProvider _timeProvider;
    private EfTransaction? _currentTransactionWrapper;
    public ITransaction? CurrentTransaction => _currentTransactionWrapper;


    public AppDbContext(DbContextOptions<AppDbContext> options, TimeProvider timeProvider) : base(options)
    {
        _timeProvider = timeProvider;
    }

    public DbSet<Event> Events { get; set; }
    public DbSet<TicketType> TicketTypes { get; set; }
    public DbSet<Booking> Bookings { get; set; }
    public DbSet<BookingItem> BookingItems { get; set; }
    public DbSet<Ticket> Tickets { get; set; }
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    public DbSet<IdempotentRequest> IdempotentRequests => Set<IdempotentRequest>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    void IApplicationDbContext.Add<T>(T entity)
    {
        _ = base.Set<T>().Add(entity);
    }

    void IApplicationDbContext.Update<T>(T entity)
    {
        _ = base.Set<T>().Update(entity);
    }

    void IApplicationDbContext.Remove<T>(T entity)
    {
        _ = base.Set<T>().Remove(entity);
    }

    public async Task<ITransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
    {
        if (_currentTransactionWrapper is not null)
        {
            return _currentTransactionWrapper;
        }

        IDbContextTransaction tx = await Database.BeginTransactionAsync(isolationLevel, cancellationToken);
        _currentTransactionWrapper = new EfTransaction(tx, () => _currentTransactionWrapper = null);
        return _currentTransactionWrapper;
    }

    // ===== Переопределённые SaveChanges с Outbox =====

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ConvertDomainEventsToOutboxMessages();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ConvertDomainEventsToOutboxMessages();
        return await base.SaveChangesAsync(cancellationToken);
    }

    private void ConvertDomainEventsToOutboxMessages()
    {
        List<EntityEntry<BaseEntity>> domainEntities = ChangeTracker
            .Entries<BaseEntity>()
            .Where(e => e.Entity.DomainEvents.Count > 0)
            .ToList();

        foreach (EntityEntry<BaseEntity>? entry in domainEntities)
        {
            List<INotification> events = entry.Entity.DomainEvents.ToList();
            entry.Entity.ClearDomainEvents();

            foreach (INotification? domainEvent in events)
            {
                DateTimeOffset now = _timeProvider.GetUtcNow();
                Type eventType = domainEvent.GetType();
                OutboxMessage outboxMessage = new(
    EventTypeRegistry.GetKey(eventType),
    JsonSerializer.Serialize(domainEvent, eventType),
    now);

                _ = OutboxMessages.Add(outboxMessage);
            }
        }
    }
    protected override void OnModelCreating(ModelBuilder builder)
    {
        _ = builder.HasDefaultSchema("public");
        base.OnModelCreating(builder);
        _ = builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        if (!optionsBuilder.IsConfigured)
        {
            _ = optionsBuilder.UseNpgsql(npgsqlOptions =>
                npgsqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(10),
                    errorCodesToAdd: null));
        }
    }
    IQueryable<T> IApplicationDbContext.Set<T>()
    {
        return base.Set<T>();
    }

    IQueryable<T> IApplicationDbContext.Query<T>()
    {
        return base.Set<T>().AsNoTracking();
    }

    async Task<T?> IApplicationDbContext.FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct) where T : class
    {
        return await query.FirstOrDefaultAsync(ct);
    }

    async Task<List<T>> IApplicationDbContext.ToListAsync<T>(IQueryable<T> query, CancellationToken ct) where T : class
    {
        return await query.ToListAsync(ct);
    }

    async Task<PaginatedList<T>> IApplicationDbContext.ToPaginatedListAsync<T>(IQueryable<T> query, int pageNumber, int pageSize, CancellationToken ct) where T : class
    {
        int count = await query.CountAsync(ct);
        List<T> items = await query.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PaginatedList<T>(items, count, pageNumber, pageSize);
    }
}