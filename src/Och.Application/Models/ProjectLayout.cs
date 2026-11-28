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

    /// <summary>Container paths inside the project that live in och's named volumes instead of the host.</summary>
    public IReadOnlyList<ProjectPrivateVolume> Private { get; init; } = [];

    /// <summary>
    /// The known project tools (Unity, .NET, ...). Files those tools generate at the project
    /// root are redirected into the private volume, so the host project is untouched.
    /// </summary>
    public bool IsolateKnownToolOutput { get; init; }
}

/// <summary>A host path from the project that is shared with the container (read-write by default).</summary>
public sealed record ProjectSyncMount
{
    /// <summary>Path relative to the project (<c>${PROJECT}/x</c> / <c>~/x</c> also accepted).</summary>
    public required string Path { get; init; }

    public bool Readonly { get; init; }
}

/// <summary>A container path inside the project backed by an och named volume.</summary>
public sealed record ProjectPrivateVolume
{
    /// <summary>Path relative to the project root.</summary>
    public required string Path { get; init; }

    /// <summary>Volume name, namespaced by och (falls back to <see cref="Path"/>).</summary>
    public string? Name { get; init; }
}
