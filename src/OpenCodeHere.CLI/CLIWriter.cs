using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.CLI;

/// <summary>Writes to the real console streams; <see cref="Console.Error"/> for errors.</summary>
public sealed class CLIWriter(TextWriter? stdout = null, TextWriter? stderr = null) : ICLIWriter
{
    private readonly TextWriter _stdout = stdout ?? Console.Out;
    private readonly TextWriter _stderr = stderr ?? Console.Error;

    public static CLIWriter Stdout => new();

    public static CLIWriter StdErr => new(stdout: Console.Error, stderr: Console.Error);

    public void WriteLine(string text) => _stdout.WriteLine(text);

    public void WriteError(string text) => _stderr.WriteLine(text);
}
