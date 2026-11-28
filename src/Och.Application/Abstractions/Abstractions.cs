using Och.Application.Models;
using Och.Application.Results;

namespace Och.Application.Abstractions;

/// <summary>Runs, builds and removes Docker resources. Never returns raw exit codes.</summary>
public interface IContainerRuntime
{
    Task<Result<int>> RunAsync(ContainerRunSpec spec, CancellationToken ct = default);

    /// <summary>Run a short-lived one-shot container (no TTY, captured output), returns exit code.</summary>
    Task<Result<int>> RunOneShotAsync(ContainerRunSpec spec, CancellationToken ct = default);

    Task<Result<string>> CaptureAsync(ContainerRunSpec spec, CancellationToken ct = default);

    Task<Result<Unit>> EnsureVolumeAsync(string name, IReadOnlyDictionary<string, string> labels, CancellationToken ct = default);

    /// <summary>True when a named volume already exists (used to tell a fresh volume from a legacy one).</summary>
    Task<Result<bool>> VolumeExistsAsync(string name, CancellationToken ct = default);

    /// <summary>Copy every file from one named volume into another (destination should be empty).</summary>
    Task<Result<Unit>> CopyVolumeAsync(string source, string destination, CancellationToken ct = default);

    /// <summary>Remove containers/volumes/images matching the labels (label filter, never name globbing).</summary>
    Task<Result<IReadOnlyList<string>>> RemoveManagedAsync(
        IReadOnlyDictionary<string, string> labels,
        ManagedResource kinds,
        CancellationToken ct = default);

    /// <summary>True when the docker CLI is present and the daemon is reachable.</summary>
    Task<Result<bool>> IsAvailableAsync(CancellationToken ct = default);
}

[Flags]
public enum ManagedResource
{
    None = 0,
    Containers = 1,
    Volumes = 2,
    Images = 4,
    All = Containers | Volumes | Images,
}

/// <summary>Chooses how to acquire the template image: pin, build-on-demand, or pull.</summary>
public interface IImageRegistry
{
    /// <summary>Ensure the image for <paramref name="templateSpec"/> exists; returns the resolved tag.</summary>
    Task<Result<string>> EnsureImageAsync(Template templateSpec, bool allowPull, CancellationToken ct = default);

    Task<Result<Unit>> PullAsync(string image, CancellationToken ct = default);

    Task<Result<Unit>> BuildAsync(ImageBuildSpec spec, CancellationToken ct = default);
}

/// <summary>Minimal filesystem viewpoint so use cases never touch <c>System.IO.File</c>.</summary>
public interface IFileSystem
{
    string HomeDirectory { get; }
    string ConfigDirectory { get; }

    /// <summary>XDG data dir (<c>$XDG_DATA_HOME</c>, default <c>~/.local/share</c>).</summary>
    string DataDirectory { get; }

    string ExpandHome(string path);
    bool DirectoryExists(string path);
    bool FileExists(string path);

    void CreateDirectory(string path);
    string ReadAllText(string path);
    void WriteAllText(string path, string content);
    void WriteAllTextAtomic(string path, string content);

    /// <summary>Create a parent directory chain if missing.</summary>
    void EnsureDirectory(string path);

    /// <summary>Chmod a path (e.g. 600, 700).</summary>
    void SetMode(string path, UnixFileMode mode);

    /// <summary>Delete a file or directory recursively; no-op if absent.</summary>
    void Delete(string path);

    IEnumerable<string> EnumerateDirectories(string path);

    /// <summary>Files directly inside <paramref name="path"/> (no recursion). Empty if absent.</summary>
    IEnumerable<string> EnumerateFiles(string path);
}

/// <summary>Loading and seeding of <c>~/.config/och/</c> (config, secrets, default templates).</summary>
public interface IConfigStore
{
    /// <summary>Load a template folder by name, e.g. <c>templates/unity</c>.</summary>
    Result<Template> LoadTemplate(string name);

    string OpenCodeConfigPath { get; }
    string SecretsEnvPath { get; }
    string KeysDirectory { get; }
    string TemplatesDirectory { get; }
    /// <summary>
    /// Seed config/templates/secrets. Built-in templates always track the binary (overwritten
    /// when changed); other files such as <c>opencode.json</c> are only created when missing.
    /// </summary>
    Result<SeedReport> SeedDefaults(bool onlyIfMissing = true);
}

public sealed record SeedReport(IReadOnlyList<string> Created, IReadOnlyList<string> Skipped);

/// <summary>Reads and writes per-project state (XDG data dir; legacy <c>/// <summary>Reads and writes <c>&lt;project&gt;/.och/state.json</c>.</summary>lt;project/// <summary>Reads and writes <c>&lt;project&gt;/.och/state.json</c>.</summary>gt;/.och/</c> is migrated).</summary>
public interface IStateStore
{
    Result<ProjectState?> Load(string projectDir);
    Result<Unit> Save(string projectDir, ProjectState state);
    Result<Unit> Delete(string projectDir);
    string StateDirectory(string projectDir);
}

/// <summary>Opens files/folders in the user's editor.</summary>
public interface IEditor
{
    Result<Unit> OpenFile(string path);
    Result<Unit> OpenDirectory(string path);
}

/// <summary>Runs a host process with an argv list (never a shell string).</summary>
public interface IProcessRunner
{
    Task<Result<ProcessResult>> RunAsync(ProcessSpec spec, CancellationToken ct = default);
}

public sealed record ProcessSpec(string FileName, IReadOnlyList<string> Arguments)
{
    /// <summary>
    /// When true, the process inherits och's stdin/stdout/stderr (needed for the opencode TUI
    /// to drive the real terminal). Output is not captured.
    /// </summary>
    public bool Interactive { get; init; }

    /// <summary>Extra environment variables set on top of the inherited environment (never replaces it).</summary>
    public IReadOnlyDictionary<string, string>? Environment { get; init; }
}

public sealed record ProcessResult(int ExitCode, string StdOut, string StdErr)
{
    public bool Succeeded => ExitCode == 0;
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

/// <summary>Void success value.</summary>
public readonly record struct Unit;
