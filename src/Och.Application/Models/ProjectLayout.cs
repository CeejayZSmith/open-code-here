using System.Text.Json.Serialization;

namespace Och.Application.Models;

/// <summary>
/// An all-project mount set. When present it replaces the template's mount/volume rules
/// for the project itself, so a run is always self-contained: nothing but the project is
/// on the host, everything else the toolchain writes lands in och's named volumes.
/// </summary>
public sealed record ProjectLayout
{
    /// <summary>Host paths (relative to the project or absolute) bind-mounted into the project.</summary>
    public IReadOnlyList<ProjectSyncMount> Synced { get; init; } = [];

    /// <summary>Paths inside the project that live in och's named volumes instead of the host.</summary>
    public IReadOnlyList<ProjectPrivateVolume> Private { get; init; } = [];

    /// <summary>
    /// Add the host-side entries of <see cref="Private"/> to the project's <c>.gitignore</c>
    /// (only when missing), so build output doesn't show up in the repository.
    /// </summary>
    public bool ManageGitIgnore { get; init; }
}

/// <summary>
/// A host path from the project that is shared with the container: a folder, a specific file,
/// or a project-root glob such as <c>*.csproj</c> (each matching file is mirrored read-only).
/// </summary>
public sealed record ProjectSyncMount
{
    /// <summary>Path relative to the project (<c>${PROJECT}/x</c> / <c>~/x</c> also accepted).</summary>
    public required string Path { get; init; }

    public bool Readonly { get; init; }

    // String form ("file") is the documented template syntax.
    [JsonConverter(typeof(JsonStringEnumConverter<ProjectSyncType>))]
    public ProjectSyncType Type { get; init; } = ProjectSyncType.Directory;}

public enum ProjectSyncType
{
    /// <summary>Folder on the host, created before the run when missing.</summary>
    Directory,

    /// <summary>Optional file on the host; not mounted at all when missing.</summary>
    File,
}

/// <summary>
/// A path inside the project that och owns (Library, Logs, obj, ...). It lives in its own
/// named volume, so host and container never share build output.
/// </summary>
public sealed record ProjectPrivateVolume
{
    /// <summary>Path relative to the project root (shown in the CLI).</summary>
    public required string Path { get; init; }

    /// <summary>Overrides the derived folder/volume name.</summary>
    public string? Name { get; init; }
}
