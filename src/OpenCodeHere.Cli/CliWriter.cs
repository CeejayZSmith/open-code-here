using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.Cli;

/// <summary>Writes to the real console streams; <see cref="Console.Error"/> for errors.</summary>
public sealed class CliWriter(TextWriter? stdout = null, TextWriter? stderr = null) : ICliWriter
{
    private readonly TextWriter _stdout = stdout ?? Console.Out;
    private readonly TextWriter _stderr = stderr ?? Console.Error;

    public static CliWriter Stdout => new();

    public static CliWriter StdErr => new(stdout: Console.Error, stderr: Console.Error);

    public void WriteLine(string text) => _stdout.WriteLine(text);

    public void WriteError(string text) => _stderr.WriteLine(text);
}
