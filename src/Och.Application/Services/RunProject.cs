using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Application.Templates;

namespace Och.Application.Services;

/// <summary>
/// Flags that influence how a run is assembled. Populated by the CLI.
/// </summary>
public sealed record RunOptions
{
    public required string ProjectDir { get; init; }

    public required string TemplateName { get; init; }

    /// <summary>Extra read-only dirs from <c>-d</c>; already resolved to absolute paths.</summary>
    public IReadOnlyList<string> ExtraDirectories { get; init; } = [];

    /// <summary>Explicit session id (<c>--session ID</c>).</summary>
    public string? SessionId { get; init; }

    /// <summary><c>--new</c>: force a fresh opencode session.</summary>
    public bool NewSession { get; init; }

    /// <summary><c>--dry-run</c>: return the spec without running anything.</summary>
    public bool DryRun { get; init; }

    /// <summary><c>OCH_DEBUG=1</c>: verbose logging (print argv, opencode --print-logs).</summary>
    public bool Debug { get; init; }

    public required int Uid { get; init; }

    public required int Gid { get; init; }

    /// <summary>Host env var names to forward (template.env resolved by the CLI into values).</summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } =
        new Dictionary<string, string>();
}

/// <summary>
/// Pure assembler: given a template, state and options, produce a <see cref="ContainerRunSpec"/>.
/// No I/O. Image existence, volume creation, setup hooks and execution live in
/// <see cref="RunPipeline"/>; this type only computes the intent.
/// </summary>
public sealed class RunProject
{
    public const string ManagedLabel = "och.managed";
    public const string ProjectLabel = "och.project";

    private readonly IFileSystem _fs;
    private readonly IConfigStore _config;

    public RunProject(IFileSystem fs, IConfigStore config)
    {
        _fs = fs;
        _config = config;
    }

    /// <summary>Host home directory (for classifying host mounts in diagnostics).</summary>
    public string HomeDirectory => _fs.HomeDirectory;

    /// <summary>True for och's own read-only config mounts (opencode config, keys, secrets).</summary>
    public bool IsOchConfigMount(ContainerMount mount) =>
        mount.Source is { } source &&
        (source == _config.OpenCodeConfigPath
         || source == _config.KeysDirectory
         || source == _config.SecretsEnvPath);

    public Result<ContainerRunSpec> Assemble(
        Template template,
        ProjectState? state,
        RunOptions options,
        string image)
    {
        if (string.IsNullOrWhiteSpace(options.ProjectDir))
        {
            return Result<ContainerRunSpec>.Fail("project directory is required.", FailureKind.Usage);
        }

        var home = _fs.HomeDirectory;
        var projectDir = options.ProjectDir;

        var session = SessionResolver.Resolve(state, options);
        var command = BuildOpenCodeCommand(session, options.Debug);

        var mounts = new List<ContainerMount>();
        if (template.Project is { } layout)
        {
            AddProjectLayout(mounts, layout, projectDir, home);
        }
        else
        {
            AddTemplateMounts(mounts, template, projectDir, home, options);
            AddTemplateVolumes(mounts, template, projectDir);
        }

        AddExternalMounts(mounts, state, options);
        AddHostConfigMounts(mounts);
        EnsureWorkspaceMain(mounts, projectDir, bindProject: template.Project is null);

        var labels = new Dictionary<string, string>
        {
            [ManagedLabel] = "true",
            [ProjectLabel] = ProjectIdentity.Hash(projectDir),
        };

        var spec = new ContainerRunSpec
        {
            Image = image,
            Name = ProjectIdentity.ContainerName(projectDir),
            Command = command,
            WorkingDirectory = "/workspace/main",
            Uid = options.Uid,
            Gid = options.Gid,
            Home = "/home/opencode",
            ShmSize = template.ShmSize,
            Mounts = mounts,
            Environment = options.Environment.Count > 0 ? options.Environment : null,            EnvFile = _fs.FileExists(_config.SecretsEnvPath) ? _config.SecretsEnvPath : null,
            Labels = labels,
        };

        return Result<ContainerRunSpec>.Ok(spec);
    }

    private static List<string> BuildOpenCodeCommand(ResolvedSession session, bool debug)
    {
        var cmd = new List<string> { "opencode" };
        if (session.SessionId is { } id && !session.IsNew)
        {
            cmd.Add("--session");
            cmd.Add(id);
        }

        if (debug)
        {
            // Surface opencode server errors (the TUI otherwise swallows them).
            cmd.Add("--print-logs");
            cmd.Add("--log-level");
            cmd.Add("DEBUG");
        }

        return cmd;
    }    private static void AddTemplateMounts(
        List<ContainerMount> mounts,
        Template template,
        string projectDir,
        string home,
        RunOptions options)
    {
        var seenTargets = new HashSet<string>();
        foreach (var m in template.Mounts ?? [])
        {
            var source = PathExpander.Expand(m.Source, projectDir, home);
            if (!seenTargets.Add(m.Target))
            {
                continue;
            }

            mounts.Add(new ContainerMount { Source = source, Target = m.Target, Readonly = m.Readonly, Create = m.Create });
        }
    }

    /// <summary>
    /// Guarantee /workspace/main exists as the working directory. Legacy templates bind the
    /// whole project there writable. A <see cref="ProjectLayout"/> template must never do that
    /// (only its listed paths may be on the host), so it gets an och volume instead.
    /// </summary>
    private static void EnsureWorkspaceMain(List<ContainerMount> mounts, string projectDir, bool bindProject)
    {
        if (mounts.Any(m => m.Target == "/workspace/main"))
        {
            return;
        }

        mounts.Insert(0, bindProject
            ? new ContainerMount { Source = projectDir, Target = "/workspace/main", Readonly = false }
            : new ContainerMount { VolumeName = ProjectIdentity.VolumeName(projectDir, "main"), Target = "/workspace/main" });
    }

    /// <summary>
    /// Project-layout mounts. The project root is one och volume; <see cref="ProjectLayout.Shared"/>
    /// paths are host binds; <see cref="ProjectLayout.Private"/> paths are mounted from empty
    /// host directories (created on demand), so the toolchain writes there without touching the
    /// host project. Mounts are ordered shallowest-first.
    /// </summary>
    private void AddProjectLayout(List<ContainerMount> mounts, ProjectLayout layout, string projectDir, string home)
    {
        var planned = new List<ContainerMount>
        {
            new() { VolumeName = ProjectIdentity.VolumeName(projectDir, "main"), Target = "/workspace/main" },
        };

        var shared = new List<string>();
        var sharedMounts = new List<ContainerMount>();
        foreach (var entry in layout.Shared)
        {
            var relative = ProjectDirectory.Normalize(entry.Path);
            var source = ProjectDirectory.Resolve(projectDir, entry.Path, home);
            var isFile = entry.Type == ProjectSharedType.File ||
                         (!_fs.DirectoryExists(source) && _fs.FileExists(source));

            // Optional files (ProjectVersion.txt, README.md, .gitignore, ...) are mounted only
            // when they exist; a missing bind source would otherwise become a directory.
            if (isFile && !_fs.FileExists(source))
            {
                continue;
            }

            shared.Add(relative);
            sharedMounts.Add(new ContainerMount
            {
                Source = source,
                Target = ProjectDirectory.ContainerPath(relative),
                Readonly = entry.Readonly,
                Create = !isFile,
            });
        }

        foreach (var privatePath in layout.Private)
        {
            var relative = ProjectDirectory.Normalize(privatePath);
            if (relative.Length == 0)
            {
                continue; // the project root itself is the volume, never container-only
            }

            // Shared mounts win: a path under a shared folder can't be excluded from it.
            if (shared.Any(s => s == relative || relative.StartsWith(s + "/", StringComparison.Ordinal)))
            {
                continue;
            }

            planned.Add(new ContainerMount
            {
                // Mounted from an empty host directory in och's data dir; the pipeline creates
                // it and hands it to the run UID (see RunPipeline volume ownership).
                Source = PrivateDirectory(projectDir, relative),
                Target = ProjectDirectory.ContainerPath(relative),
                Create = true,
                Chown = true,
            });
        }

        // Shared paths last, so a shared folder placed under a container-only path still
        // overlays it (the reverse case is dropped above).
        planned.AddRange(sharedMounts);

        foreach (var mount in planned
                     .OrderBy(m => m.Target.Count(c => c == '/'))
                     .ThenBy(m => m.Target, StringComparer.Ordinal))
        {
            mounts.Add(mount);
        }
    }

    /// <summary>
    /// Stable empty host directory for a container-only project path, under och's data dir
    /// (<c>$XDG_DATA_HOME/och/projects/&lt;hash&gt;/private/&lt;name&gt;</c>).
    /// </summary>
    private string PrivateDirectory(string projectDir, string relative) =>
        Path.Combine(
            _fs.DataDirectory,
            "och",
            "projects",
            ProjectIdentity.Hash(projectDir),
            "private",
            ProjectDirectory.PrivateName(relative));

    private static void AddTemplateVolumes(List<ContainerMount> mounts, Template template, string projectDir)    {
        foreach (var volume in template.Volumes ?? [])
        {
            if (mounts.Any(m => m.Target == volume.Target))
            {
                continue;
            }

            mounts.Add(new ContainerMount
            {
                VolumeName = ProjectIdentity.VolumeName(projectDir, volume.Name),
                Target = volume.Target,
            });
        }
    }

    private static void AddExternalMounts(List<ContainerMount> mounts, ProjectState? state, RunOptions options)
    {
        var externals = options.ExtraDirectories.Count > 0
            ? Externals.Resolve(options.ExtraDirectories)
            : (state?.Externals ?? []).ToList();

        foreach (var ext in externals)
        {
            if (mounts.Any(m => m.Target == ext.Target))
            {
                continue;
            }

            mounts.Add(new ContainerMount
            {
                Source = ext.Source,
                Target = ext.Target,
                Readonly = ext.Readonly,
            });
        }
    }

    private void AddHostConfigMounts(List<ContainerMount> mounts)
    {
        if (_fs.FileExists(_config.OpenCodeConfigPath))
        {
            mounts.Add(new ContainerMount
            {
                Source = _config.OpenCodeConfigPath,
                Target = "/home/opencode/.config/opencode/opencode.json",
                Readonly = true,
            });
        }

        if (_fs.DirectoryExists(_config.KeysDirectory))
        {
            mounts.Add(new ContainerMount
            {
                Source = _config.KeysDirectory,
                Target = "/run/och/keys",
                Readonly = true,
            });
        }
    }
}
