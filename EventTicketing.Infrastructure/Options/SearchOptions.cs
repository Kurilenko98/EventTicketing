using System.ComponentModel.DataAnnotations;

namespace EventTicketing.Infrastructure.Options;

public sealed class SearchOptions
{
    public const string SectionName = "Search";

    [Required(AllowEmptyStrings = false)]
    public string TextSearchConfig { get; init; } = "english";
}