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
        AddTemplateMounts(mounts, template, projectDir, home, options);
        AddTemplateVolumes(mounts, template, template.Name ?? options.TemplateName);
        AddExternalMounts(mounts, state, options);
        AddHostConfigMounts(mounts);
        EnsureWorkspaceMain(mounts, projectDir);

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
    /// Guarantee /workspace/main exists as the working directory. If neither a template mount
    /// nor a template volume targets it, mount the whole project there writable. Templates
    /// that mount only subfolders (e.g. unity) also provide a volume at /workspace/main, so
    /// this fallback never exposes the full project in that case.
    /// </summary>
    private static void EnsureWorkspaceMain(List<ContainerMount> mounts, string projectDir)
    {
        if (mounts.Any(m => m.Target == "/workspace/main"))
        {
            return;
        }

        mounts.Insert(0, new ContainerMount
        {
            Source = projectDir,
            Target = "/workspace/main",
            Readonly = false,
        });
    }

    private static void AddTemplateVolumes(List<ContainerMount> mounts, Template template, string templateName)
    {
        foreach (var volume in template.Volumes ?? [])
        {
            if (mounts.Any(m => m.Target == volume.Target))
            {
                continue;
            }

            mounts.Add(new ContainerMount
            {
                VolumeName = ProjectIdentity.VolumeName(templateName, volume.Name),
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
