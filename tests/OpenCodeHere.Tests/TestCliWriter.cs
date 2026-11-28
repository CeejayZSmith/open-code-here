using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.Tests;

/// <summary>An <see cref="ICliWriter"/> that records stdout and stderr separately.</summary>
internal sealed class TestCliWriter : ICliWriter
{
    public StringWriter Out { get; } = new();

    public StringWriter Err { get; } = new();

    public void WriteLine(string text) => Out.WriteLine(text);

    public void WriteError(string text) => Err.WriteLine(text);

    public string All => Out.ToString() + Err;

    public override string ToString() => $"OUT:\n{Out}\nERR:\n{Err}";
}
