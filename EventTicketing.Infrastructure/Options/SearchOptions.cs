using System.ComponentModel.DataAnnotations;

namespace EventTicketing.Infrastructure.Options;

/// <summary>
/// Configuration for full-text search.
/// </summary>
public sealed class SearchOptions
{
    /// <summary>
    /// The configuration section name.
    /// </summary>
    public const string SectionName = "Search";

    /// <summary>
    /// PostgreSQL text search configuration name (e.g., "english").
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    public string TextSearchConfig { get; init; } = "english";
}