using System.Text.Json;
using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Application.Templates;

namespace Och.Infrastructure.Io;

/// <summary>Reads/writes <c>&lt;project&gt;/.och/state.json</c> with a sibling <c>.gitignore</c>.</summary>
public sealed class JsonStateStore : IStateStore
{
    private const string StateFile = "state.json";
    private const string GitIgnore = ".gitignore";

    private readonly IFileSystem _fs;

    public JsonStateStore(IFileSystem fs) => _fs = fs;

    public string StateDirectory(string projectDir) => Path.Combine(projectDir, ".och");

    public Result<ProjectState?> Load(string projectDir)
    {
        var file = Path.Combine(StateDirectory(projectDir), StateFile);
        if (!_fs.FileExists(file))
        {
            return Result<ProjectState?>.Ok(null);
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
        return Result<Unit>.Ok(default);
    }

    public Result<Unit> Delete(string projectDir)
    {
        _fs.Delete(StateDirectory(projectDir));
        return Result<Unit>.Ok(default);
    }
}
