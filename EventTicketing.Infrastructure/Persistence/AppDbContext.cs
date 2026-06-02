using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Common;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Identity;
using EventTicketing.Infrastructure.Outbox;
using EventTicketing.Infrastructure.Persistence.Outbox;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc; // для JsonOptions
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using System.Data;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    private readonly TimeProvider _timeProvider;
    private readonly JsonSerializerOptions _jsonSerializerOptions;
    private EfTransaction? _currentTransactionWrapper;
    public ITransaction? CurrentTransaction => _currentTransactionWrapper;

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        TimeProvider timeProvider,
        IOptions<JsonOptions> jsonOptions) : base(options)
    {
        _timeProvider = timeProvider;
        _jsonSerializerOptions = jsonOptions.Value.JsonSerializerOptions;
    }

    // DbSet'ы (без изменений)
    public DbSet<Event> Events { get; set; }
    public DbSet<TicketType> TicketTypes { get; set; }
    public DbSet<Booking> Bookings { get; set; }
    public DbSet<BookingItem> BookingItems { get; set; }
    public DbSet<Ticket> Tickets { get; set; }
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    public DbSet<IdempotentRequest> IdempotentRequests => Set<IdempotentRequest>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    public async Task<ITransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
    {
        if (_currentTransactionWrapper is not null)
            return _currentTransactionWrapper;

        IDbContextTransaction tx = await Database.BeginTransactionAsync(isolationLevel, cancellationToken);
        _currentTransactionWrapper = new EfTransaction(tx, () => _currentTransactionWrapper = null);
        return _currentTransactionWrapper;
    }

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
        var domainEntities = ChangeTracker.Entries<BaseEntity>()
            .Where(e => e.Entity.DomainEvents.Count > 0)
            .ToList();

        foreach (var entry in domainEntities)
        {
            var events = entry.Entity.DomainEvents.ToList();
            entry.Entity.ClearDomainEvents();

            foreach (var domainEvent in events)
            {
                var eventType = domainEvent.GetType();
                var key = EventTypeRegistry.GetKey(eventType);
                var now = _timeProvider.GetUtcNow();

                var messageId = domainEvent is IHasMessageId hasId ? hasId.MessageId : Guid.NewGuid();

                // ЕДИНЫЕ НАСТРОЙКИ СЕРИАЛИЗАЦИИ
                var serialized = JsonSerializer.Serialize(domainEvent, eventType, _jsonSerializerOptions);
                var outboxMessage = new OutboxMessage(messageId, key, serialized, now);

                OutboxMessages.Add(outboxMessage);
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
}