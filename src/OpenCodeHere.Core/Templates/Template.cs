namespace OpenCodeHere.Core.Templates;

/// <summary>A template resolved from disk. Optional files that are absent are <c>null</c>.</summary>
/// <remarks>
/// A <see cref="TemplateKind.Project"/> template never carries <see cref="EnvFile"/> or
/// <see cref="KeysDirectory"/>: secrets live in <c>~/.config/och/</c>, never in a committed
/// project template.
/// </remarks>
/// <param name="Name">The template name (its directory).</param>
/// <param name="Directory">The template's directory on the host.</param>
/// <param name="Dockerfile">Built into an image when present.</param>
/// <param name="OpencodeConfig">
/// Merged into the container's system config, which opencode layers *under* the user's config,
/// so a template supplies defaults without replacing what the user configured.
/// </param>
/// <param name="KeysDirectory">Replaces the user's keys mount when present.</param>
/// <param name="EnvFile">Replaces the user's secrets.env when present.</param>
/// <param name="AgentsFile">Installed as the container's global AGENTS.md when present.</param>
/// <param name="ShmSize">Value for <c>--shm-size</c>, or <c>null</c> for Docker's default.</param>
/// <param name="AllowShell">Lets shell commands run without prompting in the permission baseline.</param>
/// <param name="Kind">Where the template came from.</param>
public sealed record Template(
    string Name,
    string Directory,
    string? Dockerfile,
    string? OpencodeConfig,
    string? KeysDirectory,
    string? EnvFile = null,
    string? AgentsFile = null,
    string? ShmSize = null,
    bool AllowShell = false,
    TemplateKind Kind = TemplateKind.User)
{
    /// <summary>The name a project-defined template always resolves to.</summary>
    public const string ProjectName = "project-defined";

    /// <summary>The image tag produced by <see cref="Dockerfile"/>.</summary>
    public string ImageTag => $"och-template-{Name}";
}
