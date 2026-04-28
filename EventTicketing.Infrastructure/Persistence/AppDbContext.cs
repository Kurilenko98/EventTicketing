using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Common;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Identity;
using EventTicketing.Domain.Outbox;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace EventTicketing.Infrastructure.Persistence
{
    public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>, IApplicationDbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Event> Events { get; set; }
        public DbSet<TicketType> TicketTypes { get; set; }
        public DbSet<Booking> Bookings { get; set; }
        public DbSet<BookingItem> BookingItems { get; set; }
        public DbSet<Ticket> Tickets { get; set; }
        public DbSet<OutboxMessage> OutboxMessages { get; set; }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            // Извлекаем все доменные события из отслеживаемых сущностей
            var domainEntities = ChangeTracker
                .Entries<IHasDomainEvents>()
                .Where(e => e.Entity.DomainEvents.Count > 0)
                .ToList();

            var outboxMessages = new List<OutboxMessage>();

            foreach (var entry in domainEntities)
            {
                var events = entry.Entity.DomainEvents.ToList();
                entry.Entity.ClearDomainEvents();

                foreach (var domainEvent in events)
                {
                    var outboxMessage = new OutboxMessage(
                        domainEvent.GetType().FullName!,
                        JsonSerializer.Serialize(domainEvent, domainEvent.GetType())
                    );
                    outboxMessages.Add(outboxMessage);
                }
            }

            if (outboxMessages.Count > 0)
            {
                await OutboxMessages.AddRangeAsync(outboxMessages, cancellationToken);
            }

            return await base.SaveChangesAsync(cancellationToken);
        }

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
            });

            builder.Entity<TicketType>(entity =>
            {
                entity.HasKey(tt => tt.Id);
                entity.Property(tt => tt.Name).IsRequired().HasMaxLength(100);
                entity.Property(tt => tt.Price).HasColumnType("decimal(18,2)");
                entity.Property(tt => tt.Quantity).IsRequired();
                entity.Property(tt => tt.Remaining).IsRequired();

                // Ручная настройка xmin: генерируется БД при добавлении и обновлении,
                // но клиент не должен пытаться обновить его вручную
                entity.Property(tt => tt.xmin)
                    .HasColumnName("xmin")
                    .HasColumnType("xid")
                    .IsConcurrencyToken()
                    .ValueGeneratedOnAddOrUpdate();

                entity.HasMany(tt => tt.BookingItems)
                      .WithOne(bi => bi.TicketType)
                      .HasForeignKey(bi => bi.TicketTypeId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<Booking>(entity =>
            {
                entity.HasKey(b => b.Id);
                entity.Property(b => b.UserId).IsRequired();
                entity.Property(b => b.Status).HasConversion<string>();
                entity.Property(b => b.CreatedAt).IsRequired();
                entity.Property(b => b.ExpiresAt).IsRequired();

                // Настройка xmin как токена конкурентного доступа
                entity.Property(b => b.xmin)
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
                entity.Property(m => m.RetryCount).IsRequired();
            });
        }
    }
}