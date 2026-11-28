using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.Cli;

/// <summary>Arguments for <c>run</c> and <c>rebuild</c>.</summary>
public sealed record RunArgs(string? ProjectDirectory, string? Template, bool AllowTemplateSwitch, bool DryRun);

/// <summary>Runs opencode for a project.</summary>
public sealed class RunCommand(OpenCodeRunner runner) : ICliCommand<RunArgs>
{
    public async ValueTask<int> ExecuteAsync(RunArgs args, CommandContext context)
    {
        var result = await runner.RunAsync(
            args.ProjectDirectory, args.Template, args.AllowTemplateSwitch, args.DryRun, context.CancellationToken);
        return ExitCodes.Of(result, context.Err);
    }
}

/// <summary>Rebuilds the project's image and container, then runs opencode.</summary>
public sealed class RebuildCommand(OpenCodeRunner runner) : ICliCommand<RunArgs>
{
    public async ValueTask<int> ExecuteAsync(RunArgs args, CommandContext context)
    {
        var result = await runner.RebuildAsync(
            args.ProjectDirectory, args.Template, args.AllowTemplateSwitch, args.DryRun, context.CancellationToken);
        return ExitCodes.Of(result, context.Err);
    }
}
