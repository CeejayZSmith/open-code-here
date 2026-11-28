using System.Text.Json.Serialization;

namespace Och.Application.Models;

/// <summary>
/// An all-project mount set. When present it replaces the template's mount/volume rules
/// for the project itself, so a run is always self-contained: nothing but the project is
/// on the host, everything else the toolchain writes lands in the container.
///
/// The project root is an och volume; <see cref="Shared"/> paths are the only host paths
/// inside the project; <see cref="Private"/> paths are empty on the host and belong to the
/// container. A path may not be both shared and private, and a private path may not live
/// under a shared one (mounts can't exclude from a parent mount).
/// </summary>
public sealed record ProjectLayout
{
    /// <summary>Project paths that are bind-mounted from the host (read-write unless noted).</summary>
    public IReadOnlyList<ProjectSharedPath> Shared { get; init; } = [];

    /// <summary>
    /// Project paths that are container-only: mounted from an empty host directory (created
    /// on demand), so the toolchain writes there without touching the host project.
    /// </summary>
    public IReadOnlyList<string> Private { get; init; } = [];

    /// <summary>
    /// Add the host-side entries of <see cref="Shared"/> files and <see cref="Private"/> paths
    /// to the project's <c>.gitignore</c> (only when missing).
    /// </summary>
    public bool ManageGitIgnore { get; init; }
}

/// <summary>A host path from the project shared with the container.</summary>
public sealed record ProjectSharedPath
{
    /// <summary>Path relative to the project (<c>${PROJECT}/x</c> / <c>~/x</c> also accepted).</summary>
    public required string Path { get; init; }

    public bool Readonly { get; init; }

    /// <summary>Created on the host before the run when missing (folders only).</summary>
    // String form ("file") is the documented template syntax.
    [JsonConverter(typeof(JsonStringEnumConverter<ProjectSharedType>))]
    public ProjectSharedType Type { get; init; } = ProjectSharedType.Directory;
}

public enum ProjectSharedType
{
    /// <summary>Folder on the host, created before the run when missing.</summary>
    Directory,

    /// <summary>Optional file on the host; not mounted at all when missing.</summary>
    File,
}
