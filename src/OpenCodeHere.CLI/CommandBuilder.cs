namespace OpenCodeHere.CLI;

/// <summary>One command. Its usage comes from the same definition that parses it.</summary>
public sealed class CommandBuilder
{
    private readonly List<(string Name, string Help)> _flags = [];
    private readonly List<(string Name, string Help)> _options = [];
    private readonly List<string> _aliases = [];
    private Func<ParsedArgs, CommandContext, ValueTask<int>>? _handler;

    private CommandBuilder(string name, string description)
    {
        Name = name;
        Description = description;
    }

    public string Name { get; }

    public string Description { get; }

    /// <summary>Help for the single positional argument, or <c>null</c> when none is accepted.</summary>
    public string? ArgumentHelp { get; private set; }

    public IReadOnlyList<string> Aliases => _aliases;

    internal IReadOnlyList<(string Name, string Help)> Options => [.. _flags, .. _options];

    internal bool TakesValue(string name) => _options.Any(o => o.Name == name);

    internal bool IsDefault { get; private set; }

    public static CommandBuilder Create(string name, string description) => new(name, description);

    /// <summary>Makes <c>och</c> with no command route here.</summary>
    public CommandBuilder AsDefault()
    {
        IsDefault = true;
        return this;
    }

    public CommandBuilder WithFlag(string name, string help)
    {
        _flags.Add((name, help));
        return this;
    }

    /// <summary>Declares the single positional argument this command accepts.</summary>
    public CommandBuilder WithArgument(string help)
    {
        ArgumentHelp = help;
        return this;
    }

    /// <summary>An option that takes a value: <c>--name VALUE</c>.</summary>
    public CommandBuilder WithOption(string name, string help)
    {
        _options.Add((name, help));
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

        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (!valuesOnly && token == "--")
            {
                // Everything after `--` is passed through verbatim (see `och exec`).
                valuesOnly = true;
                parsed.Rest.AddRange(tokens.Skip(index + 1));
                break;
            }

            if (token.StartsWith("--", StringComparison.Ordinal))
            {
                var name = token[2..];
                if (_options.Any(o => o.Name == name))
                {
                    if (index + 1 >= tokens.Count)
                    {
                        throw new UsageException($"option '--{name}' requires a value{Environment.NewLine}usage: {Usage()}");
                    }

                    parsed.AddValue(name, tokens[++index]);
                }
                else
                {
                    parsed.AddFlag(name, _flags.Any(f => f.Name == name), $"{Environment.NewLine}usage: {Usage()}");
                }
            }
            else if (token.StartsWith('-') && token.Length > 1)
            {
                throw new UsageException($"unknown option '{token}'{Environment.NewLine}usage: {Usage()}");
            }
            else if (ArgumentHelp is not null && parsed.Positional is null)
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
        var flags = string.Concat(_flags.Select(f => $" [--{f.Name}]"))
            + string.Concat(_options.Select(o => $" [--{o.Name} VALUE]"));
        var argument = ArgumentHelp is null ? string.Empty : " [<argument>]";
        return $"{Name}{flags}{argument}";
    }
}
