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

        builder.HasOne(bi => bi.TicketType)
               .WithMany()
               .HasForeignKey(bi => bi.TicketTypeId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}