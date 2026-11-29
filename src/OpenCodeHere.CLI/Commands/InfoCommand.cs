using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>info</c>.</summary>
public sealed record InfoArgs(string? ProjectDirectory);

/// <summary>Prints the project's container, volume, template, and image.</summary>
public sealed class InfoCommand(OpenCodeRunner runner) : ICLICommand<InfoArgs>
{
    public ValueTask<int> ExecuteAsync(InfoArgs args, CommandContext context) =>
        ValueTask.FromResult(ExitCodes.Of(runner.Info(args.ProjectDirectory), context.Err));
}
