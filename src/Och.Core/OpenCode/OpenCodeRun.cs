using Och.Core.Config;

namespace Och.Core.OpenCode;

/// <summary>Everything needed to run one opencode session.</summary>
public sealed record OpenCodeRun
{
    public const string DefaultImage = "ghcr.io/anomalyco/opencode:latest";
    public const string HomeDirectory = "/och";
    public const string WorkspaceDirectory = "/workspace";

    public required string Image { get; init; }

    public required string ProjectDirectory { get; init; }

    public required string ContainerName { get; init; }

    public required string VolumeName { get; init; }

    public required int Uid { get; init; }

    public required int Gid { get; init; }

    /// <summary>Resume this session when set.</summary>
    public string? SessionId { get; init; }

    public required SecretInputs Secrets { get; init; }

    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();
}
