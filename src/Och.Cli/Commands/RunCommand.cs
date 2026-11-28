using Och.Core.OpenCode;
using Och.Core.Results;

namespace Och.Cli;

/// <summary>Arguments for <c>run</c>.</summary>
public sealed record RunArgs(string? ProjectDirectory, bool NewSession, bool DryRun);

/// <summary>Runs opencode for a project.</summary>
public sealed class RunCommand(OpenCodeRunner runner) : ICliCommand<RunArgs>
{
    public async ValueTask<int> ExecuteAsync(RunArgs args, CommandContext context)
    {
        var result = await runner.RunAsync(args.ProjectDirectory, args.NewSession, args.DryRun, context.CancellationToken);
        return ExitCodes.Of(result, context.Err);
    }
}
