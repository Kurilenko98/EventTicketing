using System.Text.Json;
using System.Text.Json.Serialization;

namespace EventTicketing.Infrastructure.Options;

public sealed class InfrastructureJsonOptions
{
    public JsonSerializerOptions SerializerOptions { get; init; }
        = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };
}