using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

public class TicketTypeConfiguration : IEntityTypeConfiguration<TicketType>
{
    public void Configure(EntityTypeBuilder<TicketType> builder)
    {
        builder.HasKey(tt => tt.Id);
        builder.Property(tt => tt.Name).IsRequired().HasMaxLength(EventConstraints.TicketTypeNameMaxLength);
        builder.Property(tt => tt.Price).HasColumnType("decimal(18,2)");
        builder.Property(tt => tt.Quantity).IsRequired();
        builder.Property(tt => tt.Remaining).IsRequired();

        builder.Property<uint>("xmin")
              .HasColumnName("xmin")
              .HasColumnType("xid")
              .IsConcurrencyToken()
              .ValueGeneratedOnAddOrUpdate();
    }
}