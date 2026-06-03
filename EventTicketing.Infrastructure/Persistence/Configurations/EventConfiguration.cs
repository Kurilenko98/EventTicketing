// EventTicketing.Infrastructure/Persistence/Configurations/EventConfiguration.cs
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

public class EventConfiguration : IEntityTypeConfiguration<Event>
{
    private readonly SearchOptions _searchOptions;

    public EventConfiguration(SearchOptions searchOptions)
    {
        _searchOptions = searchOptions ?? throw new ArgumentNullException(nameof(searchOptions));
    }

    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(2000);
        builder.Property(e => e.Location).IsRequired().HasMaxLength(500);
        builder.Property(e => e.OrganizerId).IsRequired();

        builder.HasIndex(e => e.StartDate).HasDatabaseName("IX_Events_StartDate");
        builder.HasIndex(e => e.OrganizerId).HasDatabaseName("IX_Events_OrganizerId");

        builder.HasMany(e => e.TicketTypes)
              .WithOne(tt => tt.Event)
              .HasForeignKey(tt => tt.EventId)
              .OnDelete(DeleteBehavior.Cascade);

        // Вычисляемый столбец полнотекстового поиска с динамическим языком
        builder.Property<NpgsqlTsVector>("SearchVector")
              .HasColumnName("SearchVector")
              .HasComputedColumnSql(
                  $"to_tsvector('{_searchOptions.TextSearchConfig}', coalesce(\"Title\", '') || ' ' || coalesce(\"Description\", ''))",
                  stored: true)
              .ValueGeneratedOnAddOrUpdate();

        builder.HasIndex("SearchVector")
              .HasMethod("GIN")
              .HasDatabaseName("IX_Events_SearchVector");

        // Триграммный индекс для ILIKE '%...%' по Location
        builder.HasIndex(e => e.Location)
              .HasMethod("gin")
              .HasOperators("gin_trgm_ops")
              .HasDatabaseName("IX_Events_Location_Trgm");
    }
}