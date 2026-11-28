using System.Text.Json.Serialization;

namespace Och.Core.Projects;

[JsonSerializable(typeof(ProjectState))]
internal sealed partial class ProjectStateJsonContext : JsonSerializerContext;

/// <summary><c>.och/state.json</c> — machine-specific, frequently-changing values.</summary>
public sealed record ProjectState
{
    public const int CurrentVersion = 1;

    [JsonPropertyName("version")]
    public int Version { get; init; } = CurrentVersion;

    /// <summary>The opencode session to resume, or <c>null</c> before one has been recorded.</summary>
    [JsonPropertyName("lastSession")]
    public string? LastSession { get; init; }
}
