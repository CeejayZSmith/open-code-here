using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>run</c>.</summary>
public sealed record RunArgs(string? ProjectDirectory, string? Template, bool AllowTemplateSwitch, bool DryRun);

/// <summary>Runs opencode for a project.</summary>
public sealed class RunCommand(OpenCodeRunner runner) : ICLICommand<RunArgs>
{
    public async ValueTask<int> ExecuteAsync(RunArgs args, CommandContext context)
    {
        var result = await runner.RunAsync(
            args.ProjectDirectory, args.Template, args.AllowTemplateSwitch, args.DryRun, context.CancellationToken);
        return ExitCodes.Of(result, context.Err);
    }
}
