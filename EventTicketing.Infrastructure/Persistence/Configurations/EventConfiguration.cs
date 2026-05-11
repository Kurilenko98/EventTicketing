using EventTicketing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

public class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(2000);
        builder.Property(e => e.Location).IsRequired().HasMaxLength(200);
        builder.Property(e => e.OrganizerId).IsRequired();
        builder.HasIndex(e => e.StartDate).HasDatabaseName("IX_Events_StartDate");
        builder.HasIndex(e => e.OrganizerId).HasDatabaseName("IX_Events_OrganizerId");
        builder.HasMany(e => e.TicketTypes)
              .WithOne(tt => tt.Event)
              .HasForeignKey(tt => tt.EventId)
              .OnDelete(DeleteBehavior.Cascade);

        // Полнотекстовый поиск через теневое свойство и вычисляемый столбец
        builder.Property<NpgsqlTsVector>("SearchVector")
            .HasColumnName("SearchVector")
            .HasComputedColumnSql(
                @"to_tsvector('english', coalesce(""Title"", '') || ' ' || coalesce(""Description"", ''))",
                stored: true)
            .ValueGeneratedOnAddOrUpdate();

        builder.HasIndex("SearchVector")
            .HasMethod("GIN")
            .HasDatabaseName("IX_Events_SearchVector");
    }
}