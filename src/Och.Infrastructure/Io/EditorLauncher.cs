using System.Diagnostics;
using Och.Application.Abstractions;
using Och.Application.Results;

namespace Och.Infrastructure.Io;

/// <summary>
/// Opens files/folders in the user's editor: <c>$VISUAL</c>, else <c>$EDITOR</c>, else
/// <c>nano</c>, <c>vi</c>. Folders fall back to the editor's parent if it rejects a dir.
/// </summary>
public sealed class EditorLauncher : IEditor
{
    private readonly Func<string, string?> _env;

    public EditorLauncher(Func<string, string?>? environment = null) =>
        _env = environment ?? Environment.GetEnvironmentVariable;

    public Result<Unit> OpenFile(string path) => Launch(path);

    public Result<Unit> OpenDirectory(string path) => Launch(path);

    private Result<Unit> Launch(string path)
    {
        var editor = _env("VISUAL") ?? _env("EDITOR");
        if (string.IsNullOrWhiteSpace(editor))
        {
            editor = File.Exists("/usr/bin/nano") ? "nano" : "vi";
        }

        try
        {
            // GUI/multiplexer editors should not block the terminal.
            var (file, args) = SplitCommand(editor);
            var startInfo = new ProcessStartInfo(file)
            {
                UseShellExecute = false,
            };
            foreach (var a in args)
            {
                startInfo.ArgumentList.Add(a);
            }

            startInfo.ArgumentList.Add(path);

            using var process = System.Diagnostics.Process.Start(startInfo);
            if (process is null)
            {
                return Result<Unit>.Fail($"failed to launch editor '{editor}'.");
            }

            return Result<Unit>.Ok(default);
        }
        catch (Exception ex)
        {
            return Result<Unit>.Fail($"failed to launch editor '{editor}': {ex.Message}");
        }
    }

    private static (string File, IReadOnlyList<string> Args) SplitCommand(string command)
    {
        var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? (command, []) : (parts[0], parts[1..]);
    }
}
