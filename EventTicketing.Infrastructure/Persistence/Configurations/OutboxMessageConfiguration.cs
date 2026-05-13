using EventTicketing.Domain.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Type).IsRequired().HasMaxLength(500);
        builder.Property(m => m.Data).IsRequired().HasColumnType("jsonb");
        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.ProcessedAt);
        builder.Property(m => m.Error).HasMaxLength(1000);
        builder.Property(m => m.LastErrorMessage).HasMaxLength(2000);
        builder.Property(m => m.RetryCount).IsRequired();
        builder.Property(m => m.Status).IsRequired().HasMaxLength(20);
        builder.Property(m => m.ProcessingStartedAt);
    }
}