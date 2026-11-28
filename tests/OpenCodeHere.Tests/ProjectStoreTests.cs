using OpenCodeHere.Core.Projects;
using OpenCodeHere.Core.Results;
using OpenCodeHere.Application.IO;

namespace OpenCodeHere.Tests;

public sealed class ProjectStoreTests
{
    private static FakeFileSystem Project()
    {
        var files = new FakeFileSystem();
        files.Directories.Add("/project");
        return files;
    }

    [Fact]
    public void Open_OnUninitializedDirectory_IsNotInitializedAndCreatesNothing()
    {
        var files = Project();

        var result = new JsonProjectStore(files).Open("/project");

        Assert.Equal(FailureKind.NotInitialized, result.Failure!.Value.Kind);
        Assert.Empty(files.Contents);
    }

    [Fact]
    public void Init_CreatesOchDirectoryGitignoreAndConfig()
    {
        var files = Project();

        var result = new JsonProjectStore(files).Init("/project");

        Assert.True(result.IsSuccess);
        Assert.Equal("*\n", files.Contents["/project/.och/.gitignore"]);
        Assert.Contains("\"projectId\"", files.Contents["/project/.och/config.json"]);
        Assert.False(files.FileExists("/project/.och/state.json"));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, files.Modes["/project/.och"]);
    }

    [Fact]
    public void Init_IsIdempotentAndKeepsProjectId()
    {
        var files = Project();
        var store = new JsonProjectStore(files);

        var first = store.Init("/project").Value!.Config.ProjectId;
        var second = store.Init("/project").Value!.Config.ProjectId;

        Assert.Equal(first, second);
        Assert.Equal(2, files.Files.Count);
    }

    [Fact]
    public void Open_AfterInit_LoadsProject()
    {
        var files = Project();
        var store = new JsonProjectStore(files);
        store.Init("/project");

        var project = store.Open("/project").Value!;

        Assert.Equal($"och-{project.Config.ProjectId}", project.ContainerName);
        Assert.Equal($"och-{project.Config.ProjectId}-data", project.VolumeName);
    }
}
