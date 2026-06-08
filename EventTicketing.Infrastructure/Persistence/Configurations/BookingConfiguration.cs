using EventTicketing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.HasKey(b => b.Id);
        builder.Property(b => b.UserId).IsRequired();
        builder.Property(b => b.Status).HasConversion<string>();
        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.ExpiresAt).IsRequired();

        builder.Property<uint>("xmin")
              .HasColumnName("xmin")
              .HasColumnType("xid")
              .IsConcurrencyToken()
              .ValueGeneratedOnAddOrUpdate();

        builder.HasMany(b => b.Items)
              .WithOne(bi => bi.Booking)
              .HasForeignKey(bi => bi.BookingId)
              .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(b => b.Tickets)
              .WithOne(t => t.Booking)
              .HasForeignKey(t => t.BookingId)
              .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(b => b.UserId).HasDatabaseName("IX_Bookings_UserId");

        // Частичный индекс для BookingExpiryService: только Pending и просроченные
        builder.HasIndex(b => b.ExpiresAt)
               .HasDatabaseName("IX_Bookings_PendingExpiry")
               .HasFilter("\"Status\" = 'Pending'");
    }
}