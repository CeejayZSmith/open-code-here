using Och.Core.OpenCode;
using Och.Core.Projects;
using Och.Host.Io;

namespace Och.Tests;

public sealed class ProjectStoreTests
{
    [Fact]
    public void Open_CreatesOchDirectoryGitignoreConfigAndState()
    {
        var files = new FakeFileSystem();
        files.Directories.Add("/project");

        var result = new JsonProjectStore(files).Open("/project");

        Assert.True(result.IsSuccess);
        Assert.Equal("*\n", files.Contents["/project/.och/.gitignore"]);
        Assert.Contains("\"projectId\"", files.Contents["/project/.och/config.json"]);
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
    public void SaveState_RoundTrips()
    {
        var files = new FakeFileSystem();
        files.Directories.Add("/project");
        var store = new JsonProjectStore(files);
        var project = store.Open("/project").Value!;

        store.SaveState(project, project.State with { LastSession = "ses_1" });
        var reopened = store.Open("/project").Value!;

        Assert.Equal("ses_1", reopened.State.LastSession);
        Assert.Equal(ProjectId.ContainerName(reopened.Config.ProjectId), reopened.ContainerName);
        Assert.Equal(ProjectId.VolumeName(reopened.Config.ProjectId), reopened.VolumeName);
    }
}

public sealed class SessionParserTests
{
    [Fact]
    public void ParseSessionId_ReadsFirstId()
    {
        const string json = """[{"id":"ses_abc","title":"x"},{"id":"ses_def"}]""";
        Assert.Equal("ses_abc", OpenCodeRunner.ParseSessionId(json));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("[{}]")]
    public void ParseSessionId_ReturnsNullForUnusableInput(string json) =>
        Assert.Null(OpenCodeRunner.ParseSessionId(json));
}
