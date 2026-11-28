using OpenCodeHere.Core.Abstractions;
namespace OpenCodeHere.CLI;

/// <summary>The command table plus the top-level parser that routes to it.</summary>
public sealed class CLIApplication
{
    public const int Success = 0;
    public const int Error = 1;
    public const int UsageError = 2;
    public const int MissingDependency = 3;
    public const int NotInitialized = 128;

    private readonly List<CommandBuilder> _commands = [];

    private CLIApplication(string name, string description)
    {
        Name = name;
        Description = description;
    }

    public string Name { get; }

    public string Description { get; }

    public IReadOnlyList<CommandBuilder> Commands => _commands;

    public CommandBuilder? Default { get; private set; }

    public static CLIApplication Create(string name, string description) => new(name, description);

    public CLIApplication Add(CommandBuilder command)
    {
        if (_commands.Any(c => c.Name == command.Name || c.Aliases.Contains(command.Name)))
        {
            throw new InvalidOperationException($"duplicate command '{command.Name}'");
        }

        _commands.Add(command);
        if (command.IsDefault)
        {
            Default = command;
        }

        return this;
    }

    /// <summary>Routes <c>och</c> and <c>och COMMAND ...</c> and maps failures to exit codes.</summary>
    public async Task<int> RunAsync(string[] args, CommandContext context)
    {
        if (!_commands.Any(c => c.Name == "help"))
        {
            Add(CommandBuilder.Create("help", "Print help")
                .WithAlias("--help")
                .WithArgument("command to describe (default: all commands)")
                .WithHandler((parsed, c) =>
                    new HelpCommand(this).ExecuteAsync(new HelpArgs(parsed.Positional), c)));
        }

        var (command, rest) = Resolve(args);
        if (command is null)
        {
            return args.Length == 0
                ? ShowHelp(context.Out)
                : Fail(context.Err, $"unknown command '{args[0]}' (project directories are passed with --project-directory)");
        }

        try
        {
            return await command.InvokeAsync(command.Parse(rest), context);
        }
        catch (UsageException exception)
        {
            return Fail(context.Err, exception.Message);
        }
    }

    public int ShowHelp(ICLIWriter writer)
    {
        Help.ShowOverview(this, writer);
        return Success;
    }


    private (CommandBuilder? Command, string[] Remaining) Resolve(string[] args)
    {
        if (args.Length == 0)
        {
            return (Default, []);
        }

        var first = args[0];
        var named = _commands.FirstOrDefault(c => c.Name == first || c.Aliases.Contains(first));
        if (named is not null)
        {
            return (named, args[1..]);
        }

        if (!first.StartsWith('-'))
        {
            // A bare word is not a directory any more: project directories are explicit.
            return (null, []);
        }

        return Default is null ? (null, []) : (Default, args);
    }

    private static int Fail(ICLIWriter writer, string message)
    {
        writer.WriteError(message);
        return UsageError;
    }
}
