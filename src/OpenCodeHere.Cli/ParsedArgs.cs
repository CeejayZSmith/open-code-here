namespace OpenCodeHere.Cli;

/// <summary>Parsed arguments: the positional value (as its declared name) plus flags.</summary>
public sealed class ParsedArgs
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly HashSet<string> _flags = new(StringComparer.Ordinal);

    public string? Positional { get; set; }

    public bool IsSet(string name) => _flags.Contains(name);

    public string? Get(string name) => _values.TryGetValue(name, out var value) ? value : null;

    /// <summary>Adds a flag; unknown flags against a fixed command throw <see cref="UsageException"/>.</summary>
    internal void AddFlag(string name, bool known, string usage)
    {
        if (!known)
        {
            throw new UsageException($"unknown option '--{name}'{usage}");
        }

        _flags.Add(name);
    }

    internal void AddValue(string name, string value) => _values[name] = value;
}
