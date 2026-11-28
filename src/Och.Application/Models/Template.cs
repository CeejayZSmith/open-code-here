using System.Text.Json.Serialization;

namespace Och.Application.Models;

/// <summary>
/// A template definition, parsed from <c>templates/&lt;name&gt;/template.json</c>.
/// Every field is optional; unknown JSON members are ignored for forward compatibility.
/// </summary>
public sealed record Template
{
    public string? Name { get; init; }

    public TemplateImage Image { get; init; } = new();

    public IReadOnlyList<TemplateMount>? Mounts { get; init; }

    public IReadOnlyList<TemplateVolume>? Volumes { get; init; }

    /// <summary>Environment variable names to forward from the host into the container.</summary>
    public IReadOnlyList<string>? Env { get; init; }

    public IReadOnlyList<SetupStep>? Setup { get; init; }

    public LicenseSpec? License { get; init; }

    /// <summary>
    /// Docker <c>--shm-size</c> for the container (e.g. "4g"). Some toolchains (Unity,
    /// Chromium) need more than Docker's 64MB default. Null = Docker default.
    /// </summary>
    public string? ShmSize { get; init; }

    /// <summary>
    /// All-project self-containment. When set, the project is <em>never</em> bind-mounted as a
    /// whole: only <see cref="ProjectLayout.Synced"/> paths come from the host, and everything
    /// else inside the project (Library, obj/bin, tool output) lives in och's named volumes.
    /// </summary>
    public ProjectLayout? Project { get; init; }

    /// <summary>Absolute path to the folder this template was loaded from (not serialized).</summary>
    [JsonIgnore]
    public string? FolderPath { get; init; }
}

public sealed record TemplateImage
{
    /// <summary>Base image; used with a Dockerfile build or pulled as-is.</summary>
    public string? Base { get; init; }

    /// <summary>Build from the template folder's Dockerfile when the image is missing.</summary>
    public bool BuildOnDemand { get; init; } = true;

    /// <summary>Dockerfile path relative to the template folder.</summary>
    public string Dockerfile { get; init; } = "Dockerfile";

    /// <summary>If set, the image tag is taken verbatim from this env var (skips build/pull).</summary>
    public string? PinEnv { get; init; }
}

public sealed record TemplateMount
{
    /// <summary>Host source directory (after <c>${PROJECT}</c> / <c>~</c> expansion).</summary>
    public required string Source { get; init; }

    public required string Target { get; init; }

    public bool Readonly { get; init; }

    /// <summary>Create the source directory if missing.</summary>
    public bool Create { get; init; }
}

public sealed record TemplateVolume
{
    /// <summary>Named volume name (namespaced by och at run time).</summary>
    public required string Name { get; init; }

    public required string Target { get; init; }
}

public sealed record SetupStep
{
    /// <summary>Shell command whose success means the step is already done; skip when it exits 0.</summary>
    public string? IfMissing { get; init; }

    /// <summary>Shell command to run when the step is needed.</summary>
    public required string Run { get; init; }

    /// <summary>Extra environment variables for this step.</summary>
    public IReadOnlyDictionary<string, string> Env { get; init; } =
        new Dictionary<string, string>();
}

public sealed record LicenseSpec
{
    /// <summary>e.g. "personal".</summary>
    public string? Mode { get; init; }

    /// <summary>Shell command whose success means a license is already present.</summary>
    public required string Check { get; init; }

    /// <summary>Shell command to activate the license.</summary>
    public required string Activate { get; init; }
}
