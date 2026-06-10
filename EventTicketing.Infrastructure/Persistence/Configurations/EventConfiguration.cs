using EventTicketing.Domain.Constants;
using EventTicketing.Domain.Entities;
using EventTicketing.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;

namespace EventTicketing.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for the <see cref="Event"/> entity, including full-text
/// search and trigram indexes.
/// </summary>
public class EventConfiguration : IEntityTypeConfiguration<Event>
{
    private readonly SearchOptions _searchOptions;

    /// <summary>
    /// Initializes the configuration with search options.
    /// </summary>
    public EventConfiguration(SearchOptions searchOptions)
    {
        _searchOptions = searchOptions ?? throw new ArgumentNullException(nameof(searchOptions));
    }

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Title).IsRequired().HasMaxLength(EventConstraints.TitleMaxLength);
        builder.Property(e => e.Description).HasMaxLength(EventConstraints.DescriptionMaxLength);
        builder.Property(e => e.Location).IsRequired().HasMaxLength(EventConstraints.LocationMaxLength);
        builder.Property(e => e.OrganizerId).IsRequired();

        builder.HasIndex(e => e.StartDate).HasDatabaseName("IX_Events_StartDate");
        builder.HasIndex(e => e.OrganizerId).HasDatabaseName("IX_Events_OrganizerId");

        builder.HasMany(e => e.TicketTypes)
               .WithOne(tt => tt.Event)
               .HasForeignKey(tt => tt.EventId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.Metadata.FindNavigation(nameof(Event.TicketTypes))!
               .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Property<NpgsqlTsVector>("SearchVector")
               .HasColumnName("SearchVector")
               .HasComputedColumnSql(
                   $"to_tsvector('{_searchOptions.TextSearchConfig}', coalesce(\"Title\", '') || ' ' || coalesce(\"Description\", ''))",
                   stored: true)
               .ValueGeneratedOnAddOrUpdate();

        builder.HasIndex("SearchVector")
               .HasMethod("GIN")
               .HasDatabaseName("IX_Events_SearchVector");

        builder.HasIndex(e => e.Location)
               .HasMethod("gin")
               .HasOperators("gin_trgm_ops")
               .HasDatabaseName("IX_Events_Location_Trgm");
    }
}