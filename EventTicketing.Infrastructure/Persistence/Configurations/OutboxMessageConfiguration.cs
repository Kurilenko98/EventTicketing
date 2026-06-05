using EventTicketing.Infrastructure.Persistence.Outbox;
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
        builder.Property(m => m.Error).HasMaxLength(OutboxMessage.MaxErrorLength);
        builder.Property(m => m.RetryCount).IsRequired();
        builder.Property(m => m.ProcessingStartedAt);

        builder.Property(m => m.Status).HasConversion<string>();

        // Составной индекс для оптимальной выборки сообщений на обработку
        builder.HasIndex(m => new { m.Status, m.RetryCount })
               .HasDatabaseName("IX_OutboxMessages_Status_RetryCount");
    }
}