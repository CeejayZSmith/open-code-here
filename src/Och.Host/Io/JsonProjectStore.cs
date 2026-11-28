using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Och.Core.Abstractions;
using Och.Core.Projects;
using Och.Core.Results;

namespace Och.Host.Io;

/// <summary>Owns a project's <c>.och/</c> directory: <c>.gitignore</c>, <c>config.json</c>, <c>state.json</c>.</summary>
public sealed class JsonProjectStore(IFileSystem fileSystem) : IProjectStore
{
    private const string DirectoryName = ".och";
    private const UnixFileMode DirectoryMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    public Result<Project> Open(string projectDirectory)
    {
        var directory = Path.Combine(projectDirectory, DirectoryName);

        try
        {
            if (!fileSystem.DirectoryExists(directory))
            {
                fileSystem.CreateDirectory(directory, DirectoryMode);
                fileSystem.WriteAllText(Path.Combine(directory, ".gitignore"), "*\n");
            }

            var config = LoadOrCreate(Path.Combine(directory, "config.json"),
                ProjectConfigJsonContext.Default.ProjectConfig,
                () => new ProjectConfig { ProjectId = ProjectId.New() });

            var state = LoadOrCreate(Path.Combine(directory, "state.json"),
                ProjectStateJsonContext.Default.ProjectState,
                () => new ProjectState());

            return Result<Project>.Ok(new Project(projectDirectory, config, state));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure.Generic($"could not prepare {directory}: {exception.Message}");
        }
    }

    public Result<bool> SaveState(Project project, ProjectState state)
    {
        var path = Path.Combine(project.Directory, DirectoryName, "state.json");

        try
        {
            fileSystem.WriteAllText(path, JsonSerializer.Serialize(state, ProjectStateJsonContext.Default.ProjectState));
            return Result<bool>.Ok(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure.Generic($"could not write {path}: {exception.Message}");
        }
    }

    private T LoadOrCreate<T>(string path, JsonTypeInfo<T> typeInfo, Func<T> factory)
    {
        if (fileSystem.FileExists(path))
        {
            return JsonSerializer.Deserialize(fileSystem.ReadAllText(path), typeInfo)
                ?? throw new JsonException($"empty file: {path}");
        }

        var value = factory();
        fileSystem.WriteAllText(path, JsonSerializer.Serialize(value, typeInfo));
        return value;
    }
}
