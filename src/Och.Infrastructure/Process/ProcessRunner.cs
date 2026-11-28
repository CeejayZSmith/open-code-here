using System.Text;
using Och.Application.Abstractions;
using Och.Application.Results;

namespace Och.Infrastructure.Process;

/// <summary>
/// Executes host processes with an explicit argv list (never a shell string). This is the
/// single place where <c>System.Diagnostics.Process</c> is used.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    public async Task<Result<ProcessResult>> RunAsync(ProcessSpec spec, CancellationToken ct = default)
    {
        // Interactive (the opencode TUI) must inherit the real terminal; redirecting would
        // hand the container a pipe instead of a TTY and the TUI would exit immediately.
        if (spec.Interactive)
        {
            return await RunInheritedAsync(spec, ct);
        }

        var psi = new System.Diagnostics.ProcessStartInfo(spec.FileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var arg in spec.Arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        ApplyEnvironment(psi, spec);

        try
        {
            using var process = System.Diagnostics.Process.Start(psi);
            if (process is null)
            {
                return Result<ProcessResult>.Fail($"could not start '{spec.FileName}'.");
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
            var stderrTask = process.StandardError.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);
            var stdout = await stdoutTask;
            var stderr = await stderrTask;

            return Result<ProcessResult>.Ok(new ProcessResult(process.ExitCode, stdout, stderr));
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 2)
        {
            return Result<ProcessResult>.Fail($"'{spec.FileName}' not found on PATH.", FailureKind.MissingDependency);
        }
        catch (Exception ex)
        {
            return Result<ProcessResult>.Fail($"failed to run '{spec.FileName}': {ex.Message}");
        }
    }

    private static async Task<Result<ProcessResult>> RunInheritedAsync(ProcessSpec spec, CancellationToken ct)
    {
        var psi = new System.Diagnostics.ProcessStartInfo(spec.FileName)
        {
            RedirectStandardOutput = false,
            RedirectStandardError = false,
            UseShellExecute = false,
        };

        foreach (var arg in spec.Arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        ApplyEnvironment(psi, spec);

        try
        {
            using var process = System.Diagnostics.Process.Start(psi);
            if (process is null)
            {
                return Result<ProcessResult>.Fail($"could not start '{spec.FileName}'.");
            }

            await process.WaitForExitAsync(ct);
            return Result<ProcessResult>.Ok(new ProcessResult(process.ExitCode, string.Empty, string.Empty));
        }
        catch (Exception ex)
        {
            return Result<ProcessResult>.Fail($"failed to run '{spec.FileName}': {ex.Message}");
        }
    }

    private static void ApplyEnvironment(System.Diagnostics.ProcessStartInfo psi, ProcessSpec spec)
    {
        if (spec.Environment is not { Count: > 0 } env)
        {
            return;
        }

        foreach (var (key, value) in env)
        {
            psi.Environment[key] = value;
        }
    }
}
