using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

public class BookingItemConfiguration : IEntityTypeConfiguration<BookingItem>
{
    public void Configure(EntityTypeBuilder<BookingItem> builder)
    {
        builder.HasKey(bi => bi.Id);
        builder.Property(bi => bi.Quantity).IsRequired();
        builder.Property(bi => bi.PriceAtBooking)
               .IsRequired()
               .HasColumnType("decimal(18,2)");
        builder.Property(bi => bi.TicketTypeNameAtBooking)
               .IsRequired()
               .HasMaxLength(EventConstraints.TicketTypeNameMaxLength);
        builder.Property(bi => bi.EventId)
               .IsRequired();

        builder.HasOne(bi => bi.TicketType)
               .WithMany()
               .HasForeignKey(bi => bi.TicketTypeId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}