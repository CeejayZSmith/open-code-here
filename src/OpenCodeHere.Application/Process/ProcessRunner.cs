using System.Diagnostics;

namespace OpenCodeHere.Application.Process;

/// <summary>Runs a child process, capturing output or forwarding the terminal.</summary>
public static class ProcessRunner
{
    public sealed record Result(int ExitCode, string StdOut, string StdErr);

    public static Result Run(IReadOnlyList<string> argv, bool inheritTerminal = false, string? stdin = null)
    {
        var startInfo = new ProcessStartInfo(argv[0])
        {
            RedirectStandardOutput = !inheritTerminal,
            RedirectStandardError = !inheritTerminal,
            RedirectStandardInput = stdin is not null,
            UseShellExecute = false,
        };

        foreach (var argument in argv.Skip(1))
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = System.Diagnostics.Process.Start(startInfo)
            ?? throw new InvalidOperationException($"could not start '{argv[0]}'");

        if (stdin is not null)
        {
            process.StandardInput.Write(stdin);
            process.StandardInput.Close();
        }

        var stdout = inheritTerminal ? string.Empty : process.StandardOutput.ReadToEnd();
        var stderr = inheritTerminal ? string.Empty : process.StandardError.ReadToEnd();
        process.WaitForExit();
        return new Result(process.ExitCode, stdout, stderr);
    }
}
