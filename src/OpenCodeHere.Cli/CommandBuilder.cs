namespace OpenCodeHere.Cli;

/// <summary>One command. Its usage comes from the same definition that parses it.</summary>
public sealed class CommandBuilder
{
    private readonly List<(string Name, string Help)> _flags = [];
    private readonly List<string> _aliases = [];
    private Func<ParsedArgs, CommandContext, ValueTask<int>>? _handler;

    private CommandBuilder(string name, string description)
    {
        Name = name;
        Description = description;
    }

    public string Name { get; }

    public string Description { get; }

    /// <summary>The help for the single positional argument, or <c>null</c> if none.</summary>
    public string? ArgumentHelp { get; private set; }

    public IReadOnlyList<string> Aliases => _aliases;

    internal IReadOnlyList<(string Name, string Help)> Flags => _flags;

    internal bool IsDefault { get; private set; }

    public static CommandBuilder Create(string name, string description) => new(name, description);

    /// <summary>Makes <c>och</c> and <c>och DIR</c> route here.</summary>
    public CommandBuilder AsDefault()
    {
        IsDefault = true;
        return this;
    }

    public CommandBuilder WithArgument(string help)
    {
        ArgumentHelp = help;
        return this;
    }

    public CommandBuilder WithFlag(string name, string help)
    {
        _flags.Add((name, help));
        return this;
    }

    public CommandBuilder WithAlias(string alias)
    {
        _aliases.Add(alias);
        return this;
    }

    public CommandBuilder WithHandler(Func<ParsedArgs, CommandContext, ValueTask<int>> handler)
    {
        _handler = handler;
        return this;
    }

    internal ValueTask<int> InvokeAsync(ParsedArgs parsed, CommandContext context) =>
        _handler?.Invoke(parsed, context)
        ?? throw new InvalidOperationException($"command '{Name}' has no handler");

    /// <summary>Parses the tokens that follow the command name.</summary>
    internal ParsedArgs Parse(IReadOnlyList<string> tokens)
    {
        var parsed = new ParsedArgs();
        var valuesOnly = false;

        foreach (var token in tokens)
        {
            if (!valuesOnly && token == "--")
            {
                valuesOnly = true;
            }
            else if (!valuesOnly && token.StartsWith("--", StringComparison.Ordinal))
            {
                var name = token[2..];
                parsed.AddFlag(name, _flags.Any(f => f.Name == name), $"{Environment.NewLine}usage: {Usage()}");
            }
            else if (!valuesOnly && token.StartsWith('-') && token.Length > 1)
            {
                throw new UsageException($"unknown option '{token}'{Environment.NewLine}usage: {Usage()}");
            }
            else if (parsed.Positional is null)
            {
                parsed.Positional = token;
            }
            else
            {
                throw new UsageException($"unexpected argument '{token}'{Environment.NewLine}usage: {Usage()}");
            }
        }

        return parsed;
    }

    public string Usage()
    {
        var flags = string.Concat(_flags.Select(f => $" [--{f.Name}]"));
        var argument = ArgumentHelp is null ? string.Empty : " [dir]";
        return $"{Name}{flags}{argument}";
    }
}
