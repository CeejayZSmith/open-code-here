using OpenCodeHere.Core.Abstractions;
namespace OpenCodeHere.Cli;

/// <summary>The command table plus the top-level parser that routes to it.</summary>
public sealed class CliApplication
{
    public const int Success = 0;
    public const int Error = 1;
    public const int UsageError = 2;
    public const int MissingDependency = 3;
    public const int NotInitialized = 128;

    private readonly List<CommandBuilder> _commands = [];

    private CliApplication(string name, string description)
    {
        Name = name;
        Description = description;
    }

    public string Name { get; }

    public string Description { get; }

    public IReadOnlyList<CommandBuilder> Commands => _commands;

    public CommandBuilder? Default => _commands.FirstOrDefault(c => c.IsDefault);

    public static CliApplication Create(string name, string description) => new(name, description);

    public CliApplication Add(CommandBuilder command)
    {
        if (_commands.Any(c => c.Name == command.Name || c.Aliases.Contains(command.Name)))
        {
            throw new InvalidOperationException($"duplicate command '{command.Name}'");
        }

        _commands.Add(command);
        return this;
    }

    /// <summary>Routes <c>och</c> and <c>och COMMAND ...</c> and maps failures to exit codes.</summary>
    public async Task<int> RunAsync(string[] args, CommandContext context)
    {
        AddHelpCommand();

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

    private void AddHelpCommand()
    {
        if (_commands.Any(c => c.Name == "help"))
        {
            return;
        }

        Add(CommandBuilder.Create("help", "Print help").WithHandler((_, context) =>
            ValueTask.FromResult(ShowHelp(context.Out))));
    }

    public int ShowHelp(ICliWriter writer)
    {
        writer.WriteLine($"{Name} - {Description}");
        writer.WriteLine(string.Empty);

        var @default = Default;
        if (@default is not null)
        {
            writer.WriteLine($"usage: {Name} [options]");
            foreach (var (name, help) in @default.Options)
            {
                var label = @default.TakesValue(name) ? $"--{name} VALUE" : $"--{name}";
                writer.WriteLine($"  {label,-26} {help}");
            }

            writer.WriteLine(string.Empty);
        }

        writer.WriteLine("commands:");
        foreach (var command in _commands)
        {
            var suffix = command.IsDefault ? "  (default)" : string.Empty;
            writer.WriteLine($"  {command.Name,-12} {command.Description}{suffix}");
        }

        return Success;
    }


    private (CommandBuilder? Command, string[] Remaining) Resolve(string[] args)
    {
        if (args.Length == 0)
        {
            return (Default, []);
        }

        var first = args[0];
        if (!first.StartsWith('-'))
        {
            var command = _commands.FirstOrDefault(c => c.Name == first || c.Aliases.Contains(first));
            if (command is not null)
            {
                return (command, args[1..]);
            }

            // A bare word is not a directory any more: project directories are explicit.
            return (null, []);
        }

        return Default is null ? (null, []) : (Default, args);
    }

    private static int Fail(ICliWriter writer, string message)
    {
        writer.WriteError(message);
        return UsageError;
    }
}
