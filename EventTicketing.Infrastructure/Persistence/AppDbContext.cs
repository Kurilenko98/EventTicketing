using EventTicketing.Application.Common.Interfaces;
using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using EventTicketing.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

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

        // Здесь позже добавятся остальные DbSet 
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Конфигурация Event
            builder.Entity<Event>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Description).HasMaxLength(2000);
                entity.Property(e => e.Location).IsRequired().HasMaxLength(200);
                entity.HasMany(e => e.TicketTypes)
                      .WithOne(tt => tt.Event)
                      .HasForeignKey(tt => tt.EventId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Конфигурация TicketType (исправлено)
            builder.Entity<TicketType>(entity =>
            {
                entity.HasKey(tt => tt.Id);
                entity.Property(tt => tt.Name).IsRequired().HasMaxLength(100);
                entity.Property(tt => tt.Price).HasColumnType("decimal(18,2)");
                entity.Property(tt => tt.Quantity).IsRequired();
                entity.Property(tt => tt.Remaining).IsRequired();
                entity.Property(tt => tt.RowVersion).IsRowVersion();

                entity.HasMany(tt => tt.BookingItems)
                      .WithOne(bi => bi.TicketType)
                      .HasForeignKey(bi => bi.TicketTypeId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // Конфигурация Booking
            builder.Entity<Booking>(entity =>
            {
                entity.HasKey(b => b.Id);
                entity.Property(b => b.UserId).IsRequired();
                entity.Property(b => b.Status).HasConversion<string>();
                entity.Property(b => b.CreatedAt).IsRequired();
                entity.Property(b => b.ExpiresAt).IsRequired();

                entity.HasMany(b => b.Items)
                      .WithOne(bi => bi.Booking)
                      .HasForeignKey(bi => bi.BookingId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Конфигурация BookingItem
            builder.Entity<BookingItem>(entity =>
            {
                entity.HasKey(bi => bi.Id);
                entity.Property(bi => bi.Quantity).IsRequired();

                // Связь с TicketType уже настроена выше через HasMany
                // Здесь можно дополнительно указать уникальность, если нужно
            });

            // Конфигурация Ticket
            builder.Entity<Ticket>(entity =>
            {
                entity.HasKey(t => t.Id);
                entity.Property(t => t.TicketNumber).IsRequired().HasMaxLength(100);
                entity.Property(t => t.Status).HasConversion<string>();

                entity.HasOne(t => t.Booking)
                      .WithMany()
                      .HasForeignKey(t => t.BookingId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(t => t.TicketType)
                      .WithMany()
                      .HasForeignKey(t => t.TicketTypeId)
                      .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}