using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Cli.DryRun;
using Och.Cli.Help;
using Och.Cli.Parsing;

namespace Och.Cli;

/// <summary>
/// Thin dispatcher: parse -> validate -> run use case -> map outcome to exit code.
/// Data goes to stdout, notices/errors to stderr.
/// </summary>
public sealed class CliRunner
{
    private readonly IFileSystem _fs;
    private readonly IConfigStore _config;
    private readonly IStateStore _state;
    private readonly IEditor? _editor;
    private readonly IContainerRuntime? _runtime;
    private readonly IImageRegistry? _images;
    private readonly IClock _clock;
    private readonly Func<string?> _readLine;
    private readonly TextWriter _out;
    private readonly TextWriter _err;

    public CliRunner(
        IFileSystem fs,
        IConfigStore config,
        IStateStore state,
        TextWriter? output = null,
        TextWriter? error = null,
        IEditor? editor = null,
        IContainerRuntime? runtime = null,
        IImageRegistry? images = null,
        IClock? clock = null,
        Func<string?>? readLine = null)
    {
        _fs = fs;
        _config = config;
        _state = state;
        _out = output ?? Console.Out;
        _err = error ?? Console.Error;
        _editor = editor;
        _runtime = runtime;
        _images = images;
        _clock = clock ?? new SystemClock();
        _readLine = readLine ?? Console.ReadLine!;
    }

    /// <summary>UID to run containers as (defaults to 1000; set from libc getuid in Program).</summary>
    public int Uid { get; init; } = 1000;

    public int Gid { get; init; } = 1000;

    public int Run(IReadOnlyList<string> args)
    {
        var command = CommandLine.Parse(args);
        return command switch
        {
            Command.Help => PrintHelp(),
            Command.Version => PrintVersion(),
            Command.Invalid inv => PrintInvalid(inv),
            Command.Run run => ExecuteRun(run),
            Command.Install ins => ExecuteInstall(ins),
            Command.Uninstall uni => ExecuteUninstall(uni),
            Command.Config cfg => ExecuteConfig(cfg),
            Command.Forget fg => ExecuteForget(fg),
            Command.Doctor doc => ExecuteDoctor(doc),
            _ => NotYetImplemented(command),
        };
    }

    private int PrintHelp()
    {
        _out.WriteLine(Usage.HelpText);
        return ExitCodes.Ok;
    }

    private int PrintVersion()
    {
        _out.WriteLine($"{Usage.ProgramName} {Usage.Version}");
        return ExitCodes.Ok;
    }

    private int PrintInvalid(Command.Invalid inv)
    {
        _err.WriteLine($"{Usage.ProgramName}: {inv.Message}");
        _err.WriteLine($"Run '{Usage.ProgramName} help' for usage.");
        return ExitCodes.Usage;
    }

    private int NotYetImplemented(Command command)
    {
        _err.WriteLine($"{Usage.ProgramName}: '{command.GetType().Name}' is not implemented yet.");
        return ExitCodes.Generic;
    }

    private int ExecuteInstall(Command.Install ins)
    {
        var install = new Install(_config, _fs);
        var result = install.Execute(ins.ModifyPath, ins.Prefix);
        if (result.IsFailure)
        {
            _err.WriteLine($"{Usage.ProgramName}: {result.Error}");
            return ExitCodes.Generic;
        }

        foreach (var path in result.Value.Seed.Created)
        {
            _out.WriteLine($"created {path}");
        }

        _out.WriteLine("och: config seeded (built-in templates refreshed; your config kept).");
        if (result.Value.PathRcUpdated is { } rc)
        {
            _out.WriteLine($"och: added ~/.local/bin to PATH in {rc}");
        }

        return ExitCodes.Ok;
    }

    private int ExecuteUninstall(Command.Uninstall uni)
    {
        var projectDir = uni.Directory is { } dir ? Path.GetFullPath(_fs.ExpandHome(dir)) : null;

        // Destructive flags require confirmation unless --yes.
        if ((uni.Purge || uni.Volumes) && !uni.Yes)
        {
            var what = uni.Purge && uni.Volumes
                ? "all och config/secrets and all Docker resources"
                : uni.Purge ? "all och config/secrets"
                : projectDir is not null ? "all Docker resources created by och for this project"
                : "all Docker resources created by och";
            _err.Write($"This will remove {what}. Continue? [y/N] ");
            var answer = _readLine();
            if (answer is null || !answer.Trim().StartsWith("y", StringComparison.OrdinalIgnoreCase))
            {
                _err.WriteLine("och: aborted.");
                return ExitCodes.Generic;
            }
        }

        var runtime = uni.Volumes && _runtime is not null ? _runtime : new DryRunContainerRuntime();
        var uninstall = new Uninstall(_fs, _config, runtime);
        var result = uninstall.ExecuteAsync(uni.Purge, uni.Volumes, projectDir).GetAwaiter().GetResult();
        if (result.IsFailure)
        {
            _err.WriteLine($"{Usage.ProgramName}: {result.Error}");
            return ExitCodes.Generic;
        }

        var removed = new List<string>(result.Value.Removed);

        // Default (no destructive flags): remove the installed binary, if this is one.
        if (!uni.Purge && !uni.Volumes && Environment.ProcessPath is { } exe
            && Path.GetFileNameWithoutExtension(exe).Equals("och", StringComparison.OrdinalIgnoreCase)
            && _fs.FileExists(exe))
        {
            _fs.Delete(exe);
            removed.Add(exe);
        }

        if (removed.Count == 0)
        {
            _out.WriteLine("och: nothing to remove.");
            return ExitCodes.Ok;
        }

        foreach (var item in removed)
        {
            _out.WriteLine($"removed {item}");
        }

        return ExitCodes.Ok;
    }

    private int ExecuteConfig(Command.Config cfg)
    {
        var editor = _editor ?? new NoopEditor();
        switch (cfg.Target)
        {
            case ConfigTarget.Config:
                if (!_fs.FileExists(_config.OpenCodeConfigPath))
                {
                    _fs.EnsureDirectory(_fs.ConfigDirectory);
                    _fs.WriteAllTextAtomic(_config.OpenCodeConfigPath, "{}\n");
                }

                return Open(editor, _config.OpenCodeConfigPath);

            case ConfigTarget.Templates:
                if (cfg.Argument is { } name)
                {
                    var folder = Path.Combine(_config.TemplatesDirectory, name);
                    if (!_fs.DirectoryExists(folder))
                    {
                        _err.WriteLine($"{Usage.ProgramName}: template '{name}' not found at {folder}");
                        return ExitCodes.Usage;
                    }

                    return Open(editor, folder);
                }

                if (_fs.DirectoryExists(_config.TemplatesDirectory))
                {
                    foreach (var dir in _fs.EnumerateDirectories(_config.TemplatesDirectory))
                    {
                        _out.WriteLine(dir);
                    }
                }

                return ExitCodes.Ok;

            case ConfigTarget.File:
                var file = cfg.Argument!;
                if (!_fs.FileExists(file))
                {
                    _fs.EnsureDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                    _fs.WriteAllTextAtomic(file, string.Empty);
                }

                return Open(editor, file);
        }

        return ExitCodes.Usage;
    }

    private int Open(IEditor editor, string path)
    {
        var result = _fs.DirectoryExists(path) ? editor.OpenDirectory(path) : editor.OpenFile(path);
        if (result.IsFailure)
        {
            _err.WriteLine($"{Usage.ProgramName}: {result.Error}");
            return ExitCodes.Generic;
        }

        return ExitCodes.Ok;
    }

    private int ExecuteForget(Command.Forget fg)
    {
        var projectDir = Path.GetFullPath(_fs.ExpandHome(fg.Directory));
        var result = new Forget(_state).Execute(projectDir);
        if (result.IsFailure)
        {
            _err.WriteLine($"{Usage.ProgramName}: {result.Error}");
            return ExitCodes.Generic;
        }

        _out.WriteLine($"och: forgot state for {projectDir}");
        return ExitCodes.Ok;
    }

    private int ExecuteDoctor(Command.Doctor doc)
    {
        var projectDir = Path.GetFullPath(_fs.ExpandHome(doc.Directory));
        if (!_fs.DirectoryExists(projectDir))
        {
            _err.WriteLine($"{Usage.ProgramName}: project directory not found: {projectDir}");
            return ExitCodes.Usage;
        }

        var template = _config.LoadTemplate("full");
        if (template.IsFailure)
        {
            _err.WriteLine($"{Usage.ProgramName}: {template.Error}");
            return ExitCodes.Usage;
        }

        var options = new RunOptions
        {
            ProjectDir = projectDir,
            TemplateName = "full",
            Uid = Uid,
            Gid = Gid,
            DryRun = true,
            Environment = TerminalEnvironment(),
        };

        var runtime = _runtime ?? new DryRunContainerRuntime();
        var doctor = new Doctor(new RunProject(_fs, _config), runtime);
        var report = doctor.ExecuteAsync(template.Value, options).GetAwaiter().GetResult();
        if (report.IsFailure)
        {
            _err.WriteLine($"{Usage.ProgramName}: {report.Error}");
            return ExitCodes.Generic;
        }

        foreach (var check in report.Value.Checks)
        {
            _out.WriteLine($"  {(check.Ok ? "ok  " : "FAIL")} {check.Name}: {check.Detail}");
        }

        _out.WriteLine($"och: {projectDir}");
        return report.Value.Ok ? ExitCodes.Ok : ExitCodes.Generic;
    }

    private sealed class NoopEditor : IEditor
    {
        public Result<Unit> OpenFile(string path) => Result<Unit>.Ok(default);
        public Result<Unit> OpenDirectory(string path) => Result<Unit>.Ok(default);
    }

    private string? CaptureSession(ContainerRunSpec? runSpec, IContainerRuntime runtime)
    {
        if (runSpec is null)
        {
            return null;
        }

        var capture = new Och.Application.Sessions.SessionCapture(runtime);
        var result = capture.CaptureAsync(runSpec).GetAwaiter().GetResult();
        if (result.IsFailure || result.Value is null)
        {
            _err.WriteLine("  session: could not record last session id (next run starts fresh)");
            return null;
        }

        return result.Value;
    }

    private void PersistState(string projectDir, Command.Run run, ProjectState? existing, string? capturedSession)
    {
        var now = _clock.UtcNow;
        var externals = run.ExtraDirectories.Count > 0
            ? run.ExtraDirectories
                .Select(d => new ExternalMount
                {
                    Source = Path.GetFullPath(_fs.ExpandHome(d)),
                    Target = $"/workspace/external/{Path.GetFileName(Path.GetFullPath(_fs.ExpandHome(d)).TrimEnd('/'))}",
                    Readonly = true,
                })
                .ToList()
            : (existing?.Externals ?? []).ToList();

        var state = new ProjectState
        {
            Version = ProjectState.CurrentVersion,
            Template = run.Template,
            ProjectDir = projectDir,
            Externals = externals,
            ContainerName = ProjectIdentity.ContainerName(projectDir),
            LastSession = capturedSession ?? existing?.LastSession,
            CreatedAt = existing?.CreatedAt ?? now,
            UpdatedAt = now,
        };

        _state.Save(projectDir, state);
    }

    private sealed class SystemClock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }

    private static Dictionary<string, string> TerminalEnvironment()
    {
        var env = new Dictionary<string, string>();
        // opencode's TUI needs a real TERM; without it the container gets TERM="" and hangs.
        foreach (var key in new[] { "TERM", "COLORTERM", "TERM_PROGRAM" })
        {
            if (Environment.GetEnvironmentVariable(key) is { Length: > 0 } value)
            {
                env[key] = value;
            }
        }

        // Guarantee a usable default even if the host has none.
        env.TryAdd("TERM", "xterm-256color");
        return env;
    }

    private int ExecuteRun(Command.Run run)
    {
        var projectDir = Path.GetFullPath(_fs.ExpandHome(run.Directory));
        if (!_fs.DirectoryExists(projectDir))
        {
            _err.WriteLine($"{Usage.ProgramName}: project directory not found: {projectDir}");
            return ExitCodes.Usage;
        }

        var templateResult = _config.LoadTemplate(run.Template);
        if (templateResult.IsFailure)
        {
            _err.WriteLine($"{Usage.ProgramName}: {templateResult.Error}");
            return ExitCodes.Usage;
        }

        var template = templateResult.Value;
        var state = run.Fresh ? null : _state.Load(projectDir).Value;

        var options = new RunOptions
        {
            ProjectDir = projectDir,
            TemplateName = run.Template,
            ExtraDirectories = run.ExtraDirectories
                .Select(d => Path.GetFullPath(_fs.ExpandHome(d)))
                .ToList(),
            SessionId = run.SessionId,
            NewSession = run.NewSession,
            DryRun = run.DryRun,
            Debug = Environment.GetEnvironmentVariable("OCH_DEBUG") == "1",
            Uid = Uid,
            Gid = Gid,
            Environment = TerminalEnvironment(),
        };

        var runtime = run.DryRun || _runtime is null ? new DryRunContainerRuntime() : _runtime;
        var images = run.DryRun || _images is null ? new DryRunImageRegistry(_fs) : _images;
        var runProject = new RunProject(_fs, _config);
        var pipeline = new RunPipeline(runtime, images, _fs, runProject);

        var allowPull = !run.NoPull;
        var outcome = pipeline.ExecuteAsync(
            template, state, options, allowPull,
            onProgress: msg => _err.WriteLine($"  … {msg}")).GetAwaiter().GetResult();

        foreach (var (name, step) in outcome.Steps)
        {
            _err.WriteLine($"  {step.Describe(name)}");
        }

        if (run.DryRun && outcome.RunSpec is { } spec)
        {
            _out.WriteLine(DockerArgvFormatter.FormatRun(spec));
        }
        else if (outcome.IsSuccess)
        {
            var capturedSession = CaptureSession(outcome.RunSpec, runtime);
            PersistState(projectDir, run, state, capturedSession);
        }

        if (!outcome.IsSuccess)
        {
            _err.WriteLine($"{Usage.ProgramName}: {outcome.FailureMessage}");
            return outcome.FailureKind switch
            {
                FailureKind.Usage => ExitCodes.Usage,
                FailureKind.MissingDependency => ExitCodes.MissingDependency,
                _ => ExitCodes.Generic,
            };
        }

        return ExitCodes.Ok;
    }
}
