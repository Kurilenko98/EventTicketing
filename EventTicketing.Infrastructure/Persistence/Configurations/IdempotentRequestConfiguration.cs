using EventTicketing.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for the <see cref="IdempotentRequest"/> entity.
/// </summary>
public class IdempotentRequestConfiguration : IEntityTypeConfiguration<IdempotentRequest>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<IdempotentRequest> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.Key).IsUnique().HasDatabaseName("IX_IdempotentRequests_Key");
        builder.Property(x => x.Key).IsRequired().HasMaxLength(100);
        builder.Property(x => x.ResponseJson).IsRequired().HasColumnType("jsonb");
        builder.HasIndex(x => x.OccurredAt).HasDatabaseName("IX_IdempotentRequests_OccurredAt");
    }
}