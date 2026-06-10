using EventTicketing.Domain.Common;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Identity;
using EventTicketing.Infrastructure.Options;
using EventTicketing.Infrastructure.Outbox;
using EventTicketing.Infrastructure.Persistence.Configurations;
using EventTicketing.Infrastructure.Persistence.Outbox;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Persistence;

/// <summary>
/// The primary application database context. Inherits from <see cref="IdentityDbContext{TUser,TRole,TKey}"/>
/// for ASP.NET Core Identity support and configures the domain model, outbox,
/// idempotency, and inbox tables.
/// </summary>
public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    private readonly TimeProvider _timeProvider;
    private readonly JsonSerializerOptions _jsonSerializerOptions;
    private readonly SearchOptions _searchOptions;
    private readonly IEventTypeRegistry _eventTypeRegistry;

    /// <summary>
    /// Initializes a new instance with the required infrastructure dependencies.
    /// </summary>
    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        TimeProvider timeProvider,
        InfrastructureJsonOptions jsonOptions,
        IOptions<SearchOptions> searchOptions,
        IEventTypeRegistry eventTypeRegistry) : base(options)
    {
        _timeProvider = timeProvider;
        _jsonSerializerOptions = jsonOptions.SerializerOptions;
        _searchOptions = searchOptions.Value;
        _eventTypeRegistry = eventTypeRegistry;
    }

    /// <summary>Event aggregate.</summary>
    public DbSet<Event> Events { get; set; }
    /// <summary>Ticket type entity.</summary>
    public DbSet<TicketType> TicketTypes { get; set; }
    /// <summary>Booking aggregate.</summary>
    public DbSet<Booking> Bookings { get; set; }
    /// <summary>Booking line items.</summary>
    public DbSet<BookingItem> BookingItems { get; set; }
    /// <summary>Tickets generated from confirmed bookings.</summary>
    public DbSet<Ticket> Tickets { get; set; }
    /// <summary>Outbox messages for reliable domain event publishing.</summary>
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    /// <summary>Idempotency records for state-changing commands.</summary>
    public DbSet<IdempotentRequest> IdempotentRequests => Set<IdempotentRequest>();
    /// <summary>Inbox records for deduplication of incoming messages.</summary>
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    /// <inheritdoc/>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ConvertDomainEventsToOutboxMessages();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <inheritdoc/>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ConvertDomainEventsToOutboxMessages();
        return await base.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Intercepts entities that implement <see cref="BaseEntity"/>, serializes their
    /// domain events into <see cref="OutboxMessage"/> entries, and clears them.
    /// </summary>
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
                var key = _eventTypeRegistry.GetKey(eventType);
                var now = _timeProvider.GetUtcNow();

                var messageId = domainEvent is IHasMessageId hasId ? hasId.MessageId : Guid.NewGuid();
                var serialized = JsonSerializer.Serialize(domainEvent, eventType, _jsonSerializerOptions);
                var outboxMessage = new OutboxMessage(messageId, key, serialized, now);

                OutboxMessages.Add(outboxMessage);
            }
        }
    }

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.HasDefaultSchema("public");
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new BookingConfiguration());
        modelBuilder.ApplyConfiguration(new BookingItemConfiguration());
        modelBuilder.ApplyConfiguration(new IdempotentRequestConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new TicketConfiguration());
        modelBuilder.ApplyConfiguration(new TicketTypeConfiguration());
        modelBuilder.ApplyConfiguration(new EventConfiguration(_searchOptions));

        // Configures optimistic concurrency via the xmin system column for all BaseEntity subclasses.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType)
                    .Property(nameof(BaseEntity.Version))
                    .HasColumnName("xmin")
                    .IsRowVersion();
            }
        }
    }

    /// <inheritdoc/>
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
}