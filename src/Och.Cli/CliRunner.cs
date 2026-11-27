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
    private readonly TextWriter _out;
    private readonly TextWriter _err;

    public CliRunner(IFileSystem fs, IConfigStore config, IStateStore state, TextWriter? output = null, TextWriter? error = null)
    {
        _fs = fs;
        _config = config;
        _state = state;
        _out = output ?? Console.Out;
        _err = error ?? Console.Error;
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
            Uid = Uid,
            Gid = Gid,
        };

        // Phase 2: use dry-run adapters (real Docker comes in Phase 4).
        var runtime = new DryRunContainerRuntime();
        var images = new DryRunImageRegistry();
        var runProject = new RunProject(_fs, _config);
        var pipeline = new RunPipeline(runtime, images, _fs, runProject);

        var allowPull = !run.NoPull;
        var outcome = pipeline.ExecuteAsync(template, state, options, allowPull).GetAwaiter().GetResult();

        foreach (var (name, step) in outcome.Steps)
        {
            _err.WriteLine($"  {step.Describe(name)}");
        }

        if (run.DryRun && outcome.RunSpec is { } spec)
        {
            _out.WriteLine(DockerArgvFormatter.FormatRun(spec));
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
