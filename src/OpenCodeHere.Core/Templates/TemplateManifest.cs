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

    /// <summary>
    /// Size of <c>/dev/shm</c> for the container, e.g. <c>"1g"</c>. Docker defaults to 64 MB,
    /// which is too small for some tools (Unity's Editor needs at least 1 GB). When omitted
    /// no <c>--shm-size</c> is passed and Docker's default applies.
    /// </summary>
    [JsonPropertyName("shmSize")]
    public string? ShmSize { get; init; }

    /// <summary>
    /// When <c>true</c>, the container's permission baseline lets shell commands run without
    /// prompting, for stacks that drive builds and package managers (dotnet, node, python, unity).
    /// When omitted or <c>false</c>, shell asks, matching opencode 1's default.
    /// </summary>
    [JsonPropertyName("allowShell")]
    public bool AllowShell { get; init; }
}
