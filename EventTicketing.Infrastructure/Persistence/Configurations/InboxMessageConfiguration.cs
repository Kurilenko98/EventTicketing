using EventTicketing.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for the <see cref="InboxMessage"/> entity.
/// </summary>
public class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.HasKey(m => new { m.MessageId, m.HandlerType });
        builder.Property(m => m.HandlerType).IsRequired().HasMaxLength(500);
        builder.Property(m => m.ProcessedAt).IsRequired();
    }
}