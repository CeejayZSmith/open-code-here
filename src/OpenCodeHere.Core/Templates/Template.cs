namespace OpenCodeHere.Core.Templates;

/// <summary>A template resolved from disk. Optional files that are absent are <c>null</c>.</summary>
/// <param name="Name">The template name (its directory).</param>
/// <param name="Directory">The template's directory on the host.</param>
/// <param name="Dockerfile">Built into an image when present.</param>
/// <param name="OpencodeConfig">Replaces the user's opencode.json mount when present.</param>
/// <param name="KeysDirectory">Replaces the user's keys mount when present.</param>
/// <param name="EnvFile">Replaces the user's secrets.env when present.</param>
/// <param name="AgentsFile">Installed as the container's global AGENTS.md when present.</param>
/// <param name="ShmSize">Value for <c>--shm-size</c>, or <c>null</c> for Docker's default.</param>
public sealed record Template(
    string Name,
    string Directory,
    string? Dockerfile,
    string? OpencodeConfig,
    string? KeysDirectory,
    string? EnvFile = null,
    string? AgentsFile = null,
    string? ShmSize = null)
{
    /// <summary>The image tag produced by <see cref="Dockerfile"/>.</summary>
    public string ImageTag => $"och-template-{Name}";
}
