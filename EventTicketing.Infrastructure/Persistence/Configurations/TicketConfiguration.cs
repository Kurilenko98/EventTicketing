using EventTicketing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

public class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.TicketNumber).IsRequired().HasMaxLength(100);
        builder.Property(t => t.Status).HasConversion<string>();
        builder.HasOne(t => t.TicketType)
               .WithMany()
               .HasForeignKey(t => t.TicketTypeId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}