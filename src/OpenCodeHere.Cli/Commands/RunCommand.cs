using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.Cli;

/// <summary>Arguments for <c>run</c>.</summary>
public sealed record RunArgs(string? ProjectDirectory, bool DryRun);

/// <summary>Runs opencode for a project.</summary>
public sealed class RunCommand(OpenCodeRunner runner) : ICliCommand<RunArgs>
{
    public async ValueTask<int> ExecuteAsync(RunArgs args, CommandContext context)
    {
        var result = await runner.RunAsync(args.ProjectDirectory, args.DryRun, context.CancellationToken);
        return ExitCodes.Of(result, context.Err);
    }
}
