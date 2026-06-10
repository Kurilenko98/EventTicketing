using EventTicketing.Domain.Entities;
using EventTicketing.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for the <see cref="Ticket"/> entity.
/// </summary>
public class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.TicketNumber).IsRequired().HasMaxLength(100);

        builder.Property(t => t.Status)
               .HasConversion<string>()
               .IsRequired();

        builder.HasOne(t => t.TicketType)
               .WithMany()
               .HasForeignKey(t => t.TicketTypeId)
               .OnDelete(DeleteBehavior.Restrict);

        var allowedTicketStatuses = string.Join(", ", Enum.GetNames<TicketStatus>().Select(s => $"'{s}'"));
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Ticket_Status",
            $"\"Status\" IN ({allowedTicketStatuses})"));
    }
}