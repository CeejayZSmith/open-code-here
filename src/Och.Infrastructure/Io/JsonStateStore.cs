using System.Text.Json;
using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Application.Templates;

namespace Och.Infrastructure.Io;

/// <summary>
/// Per-project state (template, externals, resume pointer). Stored outside the project by
/// default, under the XDG data dir, so a run leaves no files on the host besides the project
/// itself. A legacy <c>&lt;project&gt;/.och/state.json</c> is still read and migrated on save.
/// </summary>
public sealed class JsonStateStore : IStateStore
{
    private const string StateFile = "state.json";
    private const string GitIgnore = ".gitignore";

    private readonly IFileSystem _fs;

    public JsonStateStore(IFileSystem fs) => _fs = fs;

    public string StateDirectory(string projectDir)
    {
        var hash = ProjectIdentity.Hash(projectDir);
        return Path.Combine(_fs.DataDirectory, "och", "projects", hash);
    }

    private static string LegacyStateDirectory(string projectDir) => Path.Combine(projectDir, ".och");

    public Result<ProjectState?> Load(string projectDir)
    {
        // Prefer the XDG location, fall back to a pre-upgrade .och/ in the project.
        var file = Path.Combine(StateDirectory(projectDir), StateFile);
        if (!_fs.FileExists(file))
        {
            file = Path.Combine(LegacyStateDirectory(projectDir), StateFile);
            if (!_fs.FileExists(file))
            {
                return Result<ProjectState?>.Ok(null);
            }
        }

        try
        {
            var state = JsonSerializer.Deserialize(_fs.ReadAllText(file), OchJsonContext.Default.ProjectState);
            return Result<ProjectState?>.Ok(state);
        }
        catch (JsonException ex)
        {
            return Result<ProjectState?>.Fail($"state file is corrupt: {ex.Message}");
        }
    }

    public Result<Unit> Save(string projectDir, ProjectState state)
    {
        var dir = StateDirectory(projectDir);
        _fs.EnsureDirectory(dir);
        _fs.WriteAllTextAtomic(Path.Combine(dir, GitIgnore), "*\n");
        var json = JsonSerializer.Serialize(state, OchJsonContext.Default.ProjectState);
        _fs.WriteAllTextAtomic(Path.Combine(dir, StateFile), json);

        // Migrate: if this project was tracked in .och/, don't leave the old copy behind.
        var legacy = LegacyStateDirectory(projectDir);
        if ((_fs.FileExists(Path.Combine(legacy, StateFile)) || _fs.FileExists(Path.Combine(legacy, GitIgnore)))
            && legacy != dir)
        {
            _fs.Delete(Path.Combine(legacy, StateFile));
            _fs.Delete(Path.Combine(legacy, GitIgnore));
            if (!_fs.EnumerateDirectories(legacy).Any() && !_fs.EnumerateFiles(legacy).Any())
            {
                _fs.Delete(legacy);
            }
        }

        return Result<Unit>.Ok(default);
    }

    public Result<Unit> Delete(string projectDir)
    {
        // forget only touches state, never the project's own files: remove the known state
        // files and the state dir when it is (or became) empty.
        var legacyDir = LegacyStateDirectory(projectDir);
        foreach (var dir in new[] { StateDirectory(projectDir), legacyDir })
        {
            _fs.Delete(Path.Combine(dir, StateFile));
            _fs.Delete(Path.Combine(dir, GitIgnore));
            if (_fs.DirectoryExists(dir) && !_fs.EnumerateFiles(dir).Any() && !_fs.EnumerateDirectories(dir).Any())
            {
                _fs.Delete(dir);
            }
        }

        return Result<Unit>.Ok(default);
    }
}
