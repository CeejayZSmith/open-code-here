namespace Och.Application.Models;

/// <summary>
/// Intent for a single <c>docker run</c>. Pure data; the Infrastructure adapter turns
/// it into an argv list. No I/O happens here.
/// </summary>
public sealed record ContainerRunSpec
{
    public required string Image { get; init; }

    public string? Name { get; init; }

    /// <summary>Container command + args appended after the image (e.g. <c>opencode</c>, <c>--session&lt;id&gt;</c>).</summary>
    public IReadOnlyList<string> Command { get; init; } = [];

    public string WorkingDirectory { get; init; } = "/workspace/main";

    /// <summary>Run as this uid:gid inside the container.</summary>
    public required int Uid { get; init; }

    public required int Gid { get; init; }

    /// <summary>HOME override inside the container.</summary>
    public string Home { get; init; } = "/home/opencode";

    /// <summary>Docker <c>--shm-size</c> value (e.g. "4g"); null = Docker default.</summary>
    public string? ShmSize { get; init; }

    /// <summary>Interactive TTY (the opencode TUI needs it).</summary>
    public bool Interactive { get; init; } = true;

    /// <summary>Remove the container when it exits.</summary>
    public bool AutoRemove { get; init; } = true;

    /// <summary>bind mounts and named volume mounts, in order.</summary>
    public IReadOnlyList<ContainerMount> Mounts { get; init; } = [];

    /// <summary>Environment variables passed with <c>-e</c> (name -> value).</summary>
    public IReadOnlyDictionary<string, string>? Environment { get; init; }

    /// <summary>Host path for <c>--env-file</c>, when present and readable.</summary>
    public string? EnvFile { get; init; }

    /// <summary>Labels applied to the container (always includes och.managed / och.project).</summary>
    public IReadOnlyDictionary<string, string> Labels { get; init; } =
        new Dictionary<string, string>();
}

/// <summary>
/// A mount inside a container. Either a host bind (<see cref="Source"/> set) or a
/// named volume (<see cref="VolumeName"/> set), never both.
/// </summary>
public sealed record ContainerMount
{
    public string? Source { get; init; }

    public string? VolumeName { get; init; }

    public required string Target { get; init; }

    public bool Readonly { get; init; }

    /// <summary>Create the host source directory if missing (host bind only).</summary>
    public bool Create { get; init; }

    /// <summary>
    /// Hand the host source to the container's run UID before the run (och-owned scratch
    /// directories only: och created it, so it must be writable by the run user).
    /// </summary>
    public bool Chown { get; init; }
}

/// <summary>
/// Intent for a <c>docker build</c>: build the template image from its folder.
/// </summary>
public sealed record ImageBuildSpec
{
    /// <summary>Absolute path to the build context (the template folder).</summary>
    public required string ContextDirectory { get; init; }

    /// <summary>Dockerfile path relative to the context.</summary>
    public required string Dockerfile { get; init; }

    /// <summary>Tag to produce.</summary>
    public required string Tag { get; init; }

    /// <summary>Build args (e.g. BASE_IMAGE).</summary>
    public IReadOnlyDictionary<string, string> BuildArgs { get; init; } =
        new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> Labels { get; init; } =
        new Dictionary<string, string>();
}
