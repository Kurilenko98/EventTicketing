using EventTicketing.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for the <see cref="OutboxMessage"/> entity.
/// </summary>
public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Type).IsRequired().HasMaxLength(500);
        builder.Property(m => m.Data).IsRequired().HasColumnType("jsonb");
        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.ProcessedAt);
        builder.Property(m => m.Error).HasMaxLength(OutboxMessage.MaxErrorLength);
        builder.Property(m => m.RetryCount).IsRequired();
        builder.Property(m => m.ProcessingStartedAt);

        builder.Property(m => m.Status).HasConversion<string>();

        // Partial index for the outbox processor: only pending messages ordered by creation time.
        builder.HasIndex(m => m.CreatedAt)
               .HasDatabaseName("IX_OutboxMessages_PendingOrdered")
               .HasFilter("\"Status\" = 'Pending'");
    }
}