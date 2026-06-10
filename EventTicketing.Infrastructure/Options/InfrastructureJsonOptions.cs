using System.Text.Json;
using System.Text.Json.Serialization;

namespace EventTicketing.Infrastructure.Options;

/// <summary>
/// Centralized JSON serialization options used across the infrastructure layer.
/// </summary>
public sealed class InfrastructureJsonOptions
{
    /// <summary>
    /// The serializer options configured for web defaults and string-to-enum conversion.
    /// </summary>
    public JsonSerializerOptions SerializerOptions { get; init; }
        = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };
}