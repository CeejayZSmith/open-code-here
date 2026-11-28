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
    /// Project-layout mounts, shallowest first so deeper paths overlay their parents:
    /// <list type="bullet">
    /// <item>the project root is an och volume (build output stays in och);</item>
    /// <item>every <see cref="ProjectSyncMount"/> is a host bind (read-write by default);</item>
    /// <item>every <see cref="ProjectPrivateVolume"/> is an och named volume.</item>
    /// </list>
    /// Only listed sync paths are ever visible from the host project.
    /// </summary>
    private void AddProjectLayout(List<ContainerMount> mounts, ProjectLayout layout, string projectDir, string home)
    {
        var planned = new List<ContainerMount>
        {
            new() { VolumeName = ProjectIdentity.VolumeName(projectDir, "main"), Target = "/workspace/main" },
        };

        foreach (var sync in layout.Synced)
        {
            if (ProjectDirectory.IsPattern(sync.Path))
            {
                // Project-root glob (e.g. *.csproj): mirror each matching file read-only.
                foreach (var file in ProjectDirectory.ExpandFiles(_fs, projectDir, sync.Path))
                {
                    planned.Add(new ContainerMount
                    {
                        Source = file,
                        Target = "/workspace/main/" + Path.GetFileName(file),
                        Readonly = true,
                    });
                }

                continue;
            }

            var source = ProjectDirectory.Resolve(projectDir, sync.Path, home);
            var isFile = sync.Type == ProjectSyncType.File || (!_fs.DirectoryExists(source) && _fs.FileExists(source));

            // Optional files (ProjectVersion.txt, README.md, .gitignore, ...) are mounted only
            // when they exist; a missing bind source would otherwise become a directory.
            if (isFile && !_fs.FileExists(source))
            {
                continue;
            }

            planned.Add(new ContainerMount
            {
                Source = source,
                Target = ProjectDirectory.ContainerPath(sync.Path),
                Readonly = sync.Readonly,
                Create = !isFile,
            });
        }

        foreach (var vol in layout.Private)
        {
            planned.Add(new ContainerMount
            {
                VolumeName = ProjectIdentity.VolumeName(projectDir, "private-" + PrivateVolumeName(vol)),
                Target = "/workspace/main/private/" + PrivateVolumeName(vol),
            });
        }

        var byDepth = planned.OrderBy(m => m.Target.Count(c => c == '/')).ThenBy(m => m.Target, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mount in byDepth)
        {
            if (seen.Add(mount.Target))
            {
                mounts.Add(mount);
            }
        }
    }

    /// <summary>
    /// Stable, distinct folder/volume name for a private project path. Globs become readable
    /// names (<c>*.csproj</c> -&gt; <c>glob-csproj</c>) so different patterns never collide.
    /// </summary>
    public static string PrivateVolumeName(ProjectPrivateVolume vol)
    {
        if (vol.Name is { Length: > 0 } explicitName)
        {
            return explicitName;
        }

        return vol.Path.Trim().Trim('/')
            .Replace("*", "glob-")
            .Replace('.', '_')
            .Replace(' ', '-');
    }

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
            ? options.ExtraDirectories.Select(dir => new ExternalMount
            {
                Source = dir,
                Target = $"/workspace/external/{Path.GetFileName(dir.TrimEnd('/'))}",
                Readonly = true,
            }).ToList()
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
