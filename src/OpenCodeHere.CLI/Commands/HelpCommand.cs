namespace OpenCodeHere.CLI;

/// <summary>Arguments for <c>help</c>.</summary>
public sealed record HelpArgs(string? Command);

/// <summary>Prints over-view help, or details for one command.</summary>
public sealed class HelpCommand(CLIApplication app) : ICLICommand<HelpArgs>
{
    public ValueTask<int> ExecuteAsync(HelpArgs args, CommandContext context)
    {
        if (args.Command is null)
        {
            Help.ShowOverview(app, context.Out);
            return ValueTask.FromResult(CLIApplication.Success);
        }

        var command = app.Commands.FirstOrDefault(c => c.Name == args.Command || c.Aliases.Contains(args.Command));
        if (command is null)
        {
            context.Err.WriteError($"unknown command '{args.Command}'");
            return ValueTask.FromResult(CLIApplication.UsageError);
        }

        Help.ShowCommand(app, command, context.Out);
        return ValueTask.FromResult(CLIApplication.Success);
    }
}
