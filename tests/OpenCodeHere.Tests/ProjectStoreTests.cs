using OpenCodeHere.Core.Projects;
using OpenCodeHere.Host.Io;

namespace OpenCodeHere.Tests;

public sealed class ProjectStoreTests
{
    [Fact]
    public void Open_CreatesOchDirectoryGitignoreAndConfig()
    {
        var files = new FakeFileSystem();
        files.Directories.Add("/project");

        var result = new JsonProjectStore(files).Open("/project");

        Assert.True(result.IsSuccess);
        Assert.Equal("*\n", files.Contents["/project/.och/.gitignore"]);
        Assert.Contains("\"projectId\"", files.Contents["/project/.och/config.json"]);
        Assert.False(files.FileExists("/project/.och/state.json"));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, files.Modes["/project/.och"]);
    }

    [Fact]
    public void Open_KeepsExistingProjectId()
    {
        var files = new FakeFileSystem();
        files.Directories.Add("/project");
        var store = new JsonProjectStore(files);

        var first = store.Open("/project").Value!.Config.ProjectId;
        var second = store.Open("/project").Value!.Config.ProjectId;

        Assert.Equal(first, second);
    }

    [Fact]
    public void Project_NamesContainerAndVolumeFromId()
    {
        var files = new FakeFileSystem();
        files.Directories.Add("/project");

        var project = new JsonProjectStore(files).Open("/project").Value!;

        Assert.Equal($"och-{project.Config.ProjectId}", project.ContainerName);
        Assert.Equal($"och-{project.Config.ProjectId}-data", project.VolumeName);
    }
}
