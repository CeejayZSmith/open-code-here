namespace OpenCodeHere.CLI;

/// <summary>The flags, options, and optional positional argument parsed for a command.</summary>
public sealed class ParsedArgs
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _repeated = new(StringComparer.Ordinal);
    private readonly HashSet<string> _flags = new(StringComparer.Ordinal);

    /// <summary>Tokens after <c>--</c>, passed through verbatim.</summary>
    public List<string> Rest { get; } = [];

    public string? Positional { get; set; }

    public bool IsSet(string name) => _flags.Contains(name);

    public string? Get(string name) => _values.TryGetValue(name, out var value) ? value : null;

    /// <summary>Every value given for a repeatable option, in order.</summary>
    public IReadOnlyList<string> GetAll(string name) =>
        _repeated.TryGetValue(name, out var values) ? values : [];

    /// <summary>Adds a flag; unknown flags against a fixed command throw <see cref="UsageException"/>.</summary>
    internal void AddFlag(string name, bool known, string usage)
    {
        if (!known)
        {
            throw new UsageException($"unknown option '--{name}'{usage}");
        }

        _flags.Add(name);
    }

    internal void AddValue(string name, string value)
    {
        _values[name] = value;
        if (!_repeated.TryGetValue(name, out var values))
        {
            _repeated[name] = values = [];
        }

        values.Add(value);
    }
}
