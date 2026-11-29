using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Projects;
using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Application.IO;

/// <summary>Owns a project's <c>.och/</c> directory: <c>.gitignore</c> and <c>config.json</c>.</summary>
public sealed class JsonProjectStore(IFileSystem fileSystem) : IProjectStore
{
    private const string DirectoryName = ".och";
    private const UnixFileMode DirectoryMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    public bool Exists(string projectDirectory) =>
        fileSystem.FileExists(Path.Combine(projectDirectory, DirectoryName, "config.json"));

    public Result<Project> Init(string projectDirectory)
    {
        var directory = Path.Combine(projectDirectory, DirectoryName);

        try
        {
            if (!fileSystem.DirectoryExists(directory))
            {
                fileSystem.CreateDirectory(directory, DirectoryMode);
                fileSystem.WriteAllText(Path.Combine(directory, ".gitignore"), "*\n");
            }

            var config = Load(Path.Combine(directory, "config.json"), ProjectConfigJsonContext.Default.ProjectConfig)
                ?? Create(Path.Combine(directory, "config.json"),
                    ProjectConfigJsonContext.Default.ProjectConfig,
                    () => new ProjectConfig { ProjectId = ProjectId.New() });

            return Result<Project>.Ok(new Project(projectDirectory, config));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure.Generic($"could not initialize {directory}: {exception.Message}");
        }
    }

    public Result<Project> Open(string projectDirectory)
    {
        if (!Exists(projectDirectory))
        {
            return Failure.NotInitialized(projectDirectory);
        }

        return Init(projectDirectory);
    }

    public Result<bool> SaveTemplate(Project project, string? templateName) =>
        Save(project, project.Config with { Template = templateName });

    public Result<bool> SaveAdditionalDirectories(Project project, IReadOnlyList<string> directories) =>
        Save(project, project.Config with { AdditionalDirectories = directories });

    private Result<bool> Save(Project project, ProjectConfig config)
    {
        var path = Path.Combine(project.Directory, DirectoryName, "config.json");

        try
        {
            fileSystem.WriteAllText(path, JsonSerializer.Serialize(config, ProjectConfigJsonContext.Default.ProjectConfig));
            return Result<bool>.Ok(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure.Generic($"could not write {path}: {exception.Message}");
        }
    }

    private T? Load<T>(string path, JsonTypeInfo<T> typeInfo) =>
        fileSystem.FileExists(path)
            ? JsonSerializer.Deserialize(fileSystem.ReadAllText(path), typeInfo)
                ?? throw new JsonException($"empty file: {path}")
            : default;

    private T Create<T>(string path, JsonTypeInfo<T> typeInfo, Func<T> factory)
    {
        var value = factory();
        fileSystem.WriteAllText(path, JsonSerializer.Serialize(value, typeInfo));
        return value;
    }
}
