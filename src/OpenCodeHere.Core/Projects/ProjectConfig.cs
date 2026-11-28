using System.Text.Json.Serialization;

namespace OpenCodeHere.Core.Projects;

[JsonSerializable(typeof(ProjectConfig))]
public sealed partial class ProjectConfigJsonContext : JsonSerializerContext;

/// <summary><c>.och/config.json</c> — slow-changing project settings.</summary>
public sealed record ProjectConfig
{
    public const int CurrentVersion = 1;

    [JsonPropertyName("version")]
    public int Version { get; init; } = CurrentVersion;

    /// <summary>Random GUID, generated once per machine and never regenerated.</summary>
    [JsonPropertyName("projectId")]
    public required string ProjectId { get; init; }
}
