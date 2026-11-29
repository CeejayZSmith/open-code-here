using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>exec</c>.</summary>
public sealed record ExecArgs(string? ProjectDirectory, IReadOnlyList<string> Command);

/// <summary>Runs a command inside the project's running container.</summary>
public sealed class ExecCommand(OpenCodeRunner runner) : ICLICommand<ExecArgs>
{
    public async ValueTask<int> ExecuteAsync(ExecArgs args, CommandContext context)
    {
        if (args.Command.Count == 0)
        {
            context.Err.WriteError($"usage: och exec [--project-directory DIR] -- <command> [args...]");
            return CLIApplication.UsageError;
        }

        var result = await runner.ExecAsync(args.ProjectDirectory, args.Command, context.CancellationToken);
        return ExitCodes.Of(result, context.Err);
    }
}
