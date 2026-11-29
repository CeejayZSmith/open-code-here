using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>info</c>.</summary>
public sealed record InfoArgs(string? ProjectDirectory);

/// <summary>Prints the project's container, volume, template, and image.</summary>
public sealed class InfoCommand(OpenCodeRunner runner) : ICLICommand<InfoArgs>
{
    public async ValueTask<int> ExecuteAsync(InfoArgs args, CommandContext context) =>
        ExitCodes.Of(
            await runner.InfoAsync(args.ProjectDirectory, context.CancellationToken),
            context.Err);
}
