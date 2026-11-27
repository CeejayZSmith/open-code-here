using Och.Application.Abstractions;
using Och.Application.Results;

namespace Och.Application.Services;

/// <summary>
/// <c>och install</c>: seed config/templates (never overwriting) and optionally amend PATH.
/// Idempotent.
/// </summary>
public sealed class Install
{
    private const string PathBlockMarker = "# och: ensure ~/.local/bin is on PATH";

    private readonly IConfigStore _config;
    private readonly IFileSystem _fs;

    public Install(IConfigStore config, IFileSystem fs)
    {
        _config = config;
        _fs = fs;
    }

    public Result<InstallOutcome> Execute(bool modifyPath, string? prefix = null)
    {
        var seed = _config.SeedDefaults(onlyIfMissing: true);
        if (seed.IsFailure)
        {
            return Result<InstallOutcome>.Fail(seed.Error!, seed.FailureKind);
        }

        string? pathBlockAdded = null;
        if (modifyPath)
        {
            var target = prefix ?? Path.Combine(_fs.HomeDirectory, ".local", "bin");
            var rc = Path.Combine(_fs.HomeDirectory, ".profile");
            if (AddPathBlock(rc, target))
            {
                pathBlockAdded = rc;
            }
        }

        return Result<InstallOutcome>.Ok(new InstallOutcome(seed.Value, pathBlockAdded));
    }

    /// <summary>Append a guarded PATH block if not already present. Returns true if the file was changed.</summary>
    private bool AddPathBlock(string rcPath, string directory)
    {
        var block = $"{PathBlockMarker}\ncase \":$PATH:\" in *\":{directory}:\"*) ;; *) export PATH=\"{directory}:$PATH\" ;; esac\n";
        var existing = _fs.FileExists(rcPath) ? _fs.ReadAllText(rcPath) : string.Empty;
        if (existing.Contains(PathBlockMarker, StringComparison.Ordinal))
        {
            return false;
        }

        var content = existing.Length == 0 || existing.EndsWith('\n')
            ? existing + block
            : existing + "\n" + block;
        _fs.WriteAllTextAtomic(rcPath, content);
        return true;
    }
}

public sealed record InstallOutcome(SeedReport Seed, string? PathRcUpdated);
