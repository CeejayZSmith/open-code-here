using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.Cli;

/// <summary>Arguments for <c>init</c>.</summary>
public sealed record InitArgs(string? ProjectDirectory, string? Template);

/// <summary>Initializes a project directory so <c>och</c> can run there.</summary>
public sealed class InitCommand(OpenCodeRunner runner) : ICliCommand<InitArgs>
{
    public ValueTask<int> ExecuteAsync(InitArgs args, CommandContext context) =>
        ValueTask.FromResult(ExitCodes.Of(runner.Init(args.ProjectDirectory, args.Template), context.Err));
}
