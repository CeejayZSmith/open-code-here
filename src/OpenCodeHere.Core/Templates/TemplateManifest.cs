using System.Text.Json.Serialization;

namespace OpenCodeHere.Core.Templates;

[JsonSerializable(typeof(TemplateManifest))]
public sealed partial class TemplateManifestJsonContext : JsonSerializerContext;

/// <summary><c>template.json</c> — the only file a template must provide.</summary>
public sealed record TemplateManifest
{
    /// <summary>Defaults to the directory name when omitted.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }
}
