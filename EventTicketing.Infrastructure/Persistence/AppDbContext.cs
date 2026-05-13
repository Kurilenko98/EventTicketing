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

    // IApplicationDbContext — явная реализация
    //IQueryable<T> IApplicationDbContext.Set<T>() => base.Set<T>().AsQueryable();
    void IApplicationDbContext.Add<T>(T entity) => base.Set<T>().Add(entity);
    void IApplicationDbContext.Update<T>(T entity) => base.Set<T>().Update(entity);
    void IApplicationDbContext.Remove<T>(T entity) => base.Set<T>().Remove(entity);
    //IQueryable<T> IApplicationDbContext.FromSqlRaw<T>(string sql, params object[] parameters) =>
    //    base.Set<T>().FromSqlRaw(sql, parameters);

    public async Task<ITransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
    {
        var tx = await Database.BeginTransactionAsync(isolationLevel, cancellationToken);
        return new EfTransaction(tx);
    }

    public ITransaction? CurrentTransaction =>
        Database.CurrentTransaction is not null
            ? new EfTransaction(Database.CurrentTransaction)
            : null;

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
                var eventType = domainEvent.GetType();
                var outboxMessage = new OutboxMessage(
                    EventTypeRegistry.GetKey(eventType),
                    JsonSerializer.Serialize(domainEvent, eventType),
                    _timeProvider
                );
                OutboxMessages.Add(outboxMessage);
            }
        }
    }
    //// Infrastructure/Persistence/Configurations/OutboxMessageConfiguration.cs
    //public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
    //{
    //    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    //    {
    //        builder.HasKey(m => m.Id);
    //        builder.Property(m => m.Type).IsRequired().HasMaxLength(500);
    //        builder.Property(m => m.Data).IsRequired().HasColumnType("jsonb");
    //        builder.Property(m => m.CreatedAt).IsRequired();
    //        builder.Property(m => m.ProcessedAt);
    //        builder.Property(m => m.LastErrorMessage).HasMaxLength(2000);
    //        builder.Property(m => m.RetryCount).IsRequired();
    //        builder.Property(m => m.Status).IsRequired().HasMaxLength(20);
    //        builder.Property(m => m.ProcessingStartedAt).IsRequired(false);
    //    }
    //}
    // ===== Конфигурация модели =====

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema("public");
        base.OnModelCreating(builder);

        builder.Entity<Event>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Description).HasMaxLength(2000);
            entity.Property(e => e.Location).IsRequired().HasMaxLength(200);
            entity.Property(e => e.OrganizerId).IsRequired();
            entity.HasIndex(e => e.StartDate).HasDatabaseName("IX_Events_StartDate");
            entity.HasIndex(e => e.OrganizerId).HasDatabaseName("IX_Events_OrganizerId");
            entity.HasMany(e => e.TicketTypes)
                  .WithOne(tt => tt.Event)
                  .HasForeignKey(tt => tt.EventId)
                  .OnDelete(DeleteBehavior.Cascade);

            // Новый полнотекстовый поиск
            entity.Property<NpgsqlTsVector>("SearchVector")
                .HasColumnName("SearchVector")
                .HasComputedColumnSql(
                    @"to_tsvector('english', coalesce(""Title"", '') || ' ' || coalesce(""Description"", ''))",
                    stored: true)
                .ValueGeneratedOnAddOrUpdate();

            entity.HasIndex("SearchVector")
                .HasMethod("GIN")
                .HasDatabaseName("IX_Events_SearchVector");
        });

        builder.Entity<TicketType>(entity =>
        {
            entity.HasKey(tt => tt.Id);
            entity.Property(tt => tt.Name).IsRequired().HasMaxLength(100);
            entity.Property(tt => tt.Price).HasColumnType("decimal(18,2)");
            entity.Property(tt => tt.Quantity).IsRequired();
            entity.Property(tt => tt.Remaining).IsRequired();

            entity.Property<uint>("xmin")
                  .HasColumnName("xmin")
                  .HasColumnType("xid")
                  .IsConcurrencyToken()
                  .ValueGeneratedOnAddOrUpdate();
        });

        builder.Entity<Booking>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.UserId).IsRequired();
            entity.Property(b => b.Status).HasConversion<string>();
            entity.Property(b => b.CreatedAt).IsRequired();
            entity.Property(b => b.ExpiresAt).IsRequired();

            entity.Property<uint>("xmin")
                  .HasColumnName("xmin")
                  .HasColumnType("xid")
                  .IsConcurrencyToken()
                  .ValueGeneratedOnAddOrUpdate();

            entity.HasMany(b => b.Items)
                  .WithOne(bi => bi.Booking)
                  .HasForeignKey(bi => bi.BookingId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(b => b.Tickets)
                  .WithOne(t => t.Booking)
                  .HasForeignKey(t => t.BookingId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(b => b.UserId).HasDatabaseName("IX_Bookings_UserId");
            entity.HasIndex(b => b.Status).HasDatabaseName("IX_Bookings_Status");
            entity.HasIndex(b => b.ExpiresAt).HasDatabaseName("IX_Bookings_ExpiresAt");
        });

        builder.Entity<BookingItem>(entity =>
        {
            entity.HasKey(bi => bi.Id);
            entity.Property(bi => bi.Quantity).IsRequired();

            entity.HasOne(bi => bi.TicketType)
      .WithMany()
      .HasForeignKey(bi => bi.TicketTypeId)
      .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Ticket>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.TicketNumber).IsRequired().HasMaxLength(100);
            entity.Property(t => t.Status).HasConversion<string>();
            entity.HasOne(t => t.TicketType)
                  .WithMany()
                  .HasForeignKey(t => t.TicketTypeId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<OutboxMessage>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Type).IsRequired().HasMaxLength(500);
            entity.Property(m => m.Data).IsRequired().HasColumnType("jsonb");
            entity.Property(m => m.CreatedAt).IsRequired();
            entity.Property(m => m.ProcessedAt);
            entity.Property(m => m.Error).HasMaxLength(1000);
            entity.Property(m => m.LastErrorMessage).HasMaxLength(2000);
            entity.Property(m => m.RetryCount).IsRequired();
            entity.Property(m => m.Status).IsRequired().HasMaxLength(20);
            entity.Property(m => m.ProcessingStartedAt);
        });

        builder.Entity<IdempotentRequest>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Key).IsUnique().HasDatabaseName("IX_IdempotentRequests_Key");
            e.Property(x => x.Key).IsRequired().HasMaxLength(100);
            e.Property(x => x.ResponseJson).IsRequired().HasColumnType("jsonb");
            e.HasIndex(x => x.OccurredAt).HasDatabaseName("IX_IdempotentRequests_OccurredAt");
        });

        builder.Entity<InboxMessage>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.MessageType).IsRequired().HasMaxLength(500);
            e.Property(m => m.ProcessedAt).IsRequired();
        });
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
}