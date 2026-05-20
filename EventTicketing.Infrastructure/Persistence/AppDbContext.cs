using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Application.Common.Models;
using EventTicketing.Domain.Common;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Outbox;
using EventTicketing.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;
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

    void IApplicationDbContext.Add<T>(T entity) => base.Set<T>().Add(entity);
    void IApplicationDbContext.Update<T>(T entity) => base.Set<T>().Update(entity);
    void IApplicationDbContext.Remove<T>(T entity) => base.Set<T>().Remove(entity);

    public async Task<ITransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
    {
        if (_currentTransactionWrapper is not null)
            return _currentTransactionWrapper;

        var tx = await Database.BeginTransactionAsync(isolationLevel, cancellationToken);
        _currentTransactionWrapper = new EfTransaction(tx, () => _currentTransactionWrapper = null);
        return _currentTransactionWrapper;
    }
    public override void Dispose()
    {
        _currentTransactionWrapper = null;
        base.Dispose();
    }

    public override async ValueTask DisposeAsync()
    {
        _currentTransactionWrapper = null;
        await base.DisposeAsync();
    }

    //public ITransaction? CurrentTransaction =>
    //    Database.CurrentTransaction is not null
    //        ? new EfTransaction(Database.CurrentTransaction)
    //        : null;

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
        var domainEntities = ChangeTracker
            .Entries<BaseEntity>()
            .Where(e => e.Entity.DomainEvents.Count > 0)
            .ToList();

        foreach (var entry in domainEntities)
        {
            var events = entry.Entity.DomainEvents.ToList();
            entry.Entity.ClearDomainEvents();

            foreach (var domainEvent in events)
            {
                var now = _timeProvider.GetUtcNow();
                var eventType = domainEvent.GetType();
                var outboxMessage = new OutboxMessage(
    EventTypeRegistry.GetKey(eventType),
    JsonSerializer.Serialize(domainEvent, eventType),
    now);

                OutboxMessages.Add(outboxMessage);
            }
        }
    }
    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema("public");
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseNpgsql(npgsqlOptions =>
                npgsqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(10),
                    errorCodesToAdd: null));
        }
    }
    public async Task<int> ExecuteSqlInterpolatedAsync(FormattableString sql, CancellationToken cancellationToken = default)
    {
        return await Database.ExecuteSqlInterpolatedAsync(sql, cancellationToken);
    }

    IQueryable<T> IApplicationDbContext.Set<T>() => base.Set<T>(); // без AsNoTracking
    IQueryable<T> IApplicationDbContext.Query<T>() => base.Set<T>().AsNoTracking();

    async Task<T?> IApplicationDbContext.FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct) where T : class
        => await query.FirstOrDefaultAsync(ct);

    async Task<List<T>> IApplicationDbContext.ToListAsync<T>(IQueryable<T> query, CancellationToken ct) where T : class
        => await query.ToListAsync(ct);

    async Task<PaginatedList<T>> IApplicationDbContext.ToPaginatedListAsync<T>(IQueryable<T> query, int pageNumber, int pageSize, CancellationToken ct) where T : class
    {
        var count = await query.CountAsync(ct);
        var items = await query.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PaginatedList<T>(items, count, pageNumber, pageSize);
    }
    public async Task<int> ExecuteSqlAsync(FormattableString sql, CancellationToken ct = default)
    => await Database.ExecuteSqlAsync(sql, ct);
}