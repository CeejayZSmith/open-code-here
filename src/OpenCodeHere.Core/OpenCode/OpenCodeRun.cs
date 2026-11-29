using OpenCodeHere.Core.Config;

namespace OpenCodeHere.Core.OpenCode;

/// <summary>Everything needed to run one opencode session.</summary>
public sealed record OpenCodeRun
{
    public const string DefaultImage = "ghcr.io/anomalyco/opencode:latest";
    public const string HomeDirectory = "/och";
    public const string WorkspaceDirectory = "/workspace";

    /// <summary>Read-only additional directories are mounted under this container path.</summary>
    public const string AdditionalDirectoryRoot = "/additional";

    public required string Image { get; init; }

    public required string ProjectDirectory { get; init; }

    public required string ContainerName { get; init; }

    public required string VolumeName { get; init; }

    public required int Uid { get; init; }

    public required int Gid { get; init; }

    public required SecretInputs Secrets { get; init; }

    /// <summary>
    /// True when the image's own entrypoint should be used. Template images define one
    /// (for setup); the stock image's is already <c>opencode</c>.
    /// </summary>
    public bool UseImageEntrypoint { get; init; }

    /// <summary>Installed as the container's global <c>AGENTS.md</c> when set.</summary>
    public string? AgentsFile { get; init; }

    /// <summary>Value for <c>--shm-size</c>, or <c>null</c> for Docker's default.</summary>
    public string? ShmSize { get; init; }

    /// <summary>
    /// Extra host directories mounted read-only, as <c>(HostPath, ContainerPath)</c> pairs.
    /// Used for additional project sources the agent may read but not modify.
    /// </summary>
    public IReadOnlyList<ReadOnlyMount> ReadOnlyMounts { get; init; } = [];

    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();
}
