using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>rebuild</c>.</summary>
public sealed record RebuildArgs(string? ProjectDirectory, string? Template, bool AllowTemplateSwitch, bool DryRun);

/// <summary>Rebuilds the project's image and container, then runs opencode.</summary>
public sealed class RebuildCommand(OpenCodeRunner runner) : ICLICommand<RebuildArgs>
{
    public async ValueTask<int> ExecuteAsync(RebuildArgs args, CommandContext context)
    {
        var result = await runner.RebuildAsync(
            args.ProjectDirectory, args.Template, args.AllowTemplateSwitch, args.DryRun, context.CancellationToken);
        return ExitCodes.Of(result, context.Err);
    }
}
