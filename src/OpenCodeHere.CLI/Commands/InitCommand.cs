using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>init</c>.</summary>
public sealed record InitArgs(string? ProjectDirectory, string? Template, string? AdditionalDirectory);

/// <summary>Initializes a project directory so <c>och</c> can run there.</summary>
public sealed class InitCommand(OpenCodeRunner runner) : ICLICommand<InitArgs>
{
    public ValueTask<int> ExecuteAsync(InitArgs args, CommandContext context) =>
        ValueTask.FromResult(ExitCodes.Of(
            runner.Init(
                args.ProjectDirectory,
                args.Template,
                args.AdditionalDirectory is null ? [] : [args.AdditionalDirectory]),
            context.Err));
}
