using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for the <see cref="Booking"/> entity.
/// </summary>
public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.HasKey(b => b.Id);
        builder.Property(b => b.UserId).IsRequired();

        builder.Property(b => b.Status)
               .HasConversion<string>()
               .IsRequired();

        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.ExpiresAt).IsRequired();

        builder.HasMany(b => b.Items)
              .WithOne(bi => bi.Booking)
              .HasForeignKey(bi => bi.BookingId)
              .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(b => b.Tickets)
              .WithOne(t => t.Booking)
              .HasForeignKey(t => t.BookingId)
              .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(b => b.UserId).HasDatabaseName("IX_Bookings_UserId");

        string pendingStatusStr = BookingStatus.Pending.ToString();
        builder.HasIndex(b => b.ExpiresAt)
               .HasDatabaseName("IX_Bookings_PendingExpiry")
               .HasFilter($"\"Status\" = '{pendingStatusStr}'");

        var allowedBookingStatuses = string.Join(", ", Enum.GetNames<BookingStatus>().Select(s => $"'{s}'"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Booking_Status",
            $"\"Status\" IN ({allowedBookingStatuses})"));
    }
}