using Och.Application.Models;
using Och.Infrastructure.Io;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>
/// State lives under the XDG data dir, not in the project: a run leaves no files on the host
/// besides the project itself. Pre-upgrade <c>.och/</c> state is migrated and cleaned up.
/// </summary>
public sealed class StateLocationTests
{
    private static ProjectState State() => new()
    {
        Template = "full",
        ProjectDir = "/proj",
        ContainerName = "och-x",
        LastSession = "ses_1",
    };

    [Fact]
    public void Save_WritesOutsideTheProject()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var store = new JsonStateStore(fs);

        store.Save("/proj", State());

        Assert.StartsWith(Path.Combine(fs.DataDirectory, "och", "projects"), store.StateDirectory("/proj"));
        Assert.False(fs.FileExists("/proj/.och/state.json"));
    }

    [Fact]
    public void SaveAndLoad_RoundTrip()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var store = new JsonStateStore(fs);

        store.Save("/proj", State());
        var loaded = store.Load("/proj");

        Assert.Equal("ses_1", loaded.Value?.LastSession);
    }

    [Fact]
    public void Load_FallsBackToLegacyOchDirectory_AndSaveMigrates()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        fs.AddDirectory("/proj/.och");
        fs.AddFile("/proj/.och/state.json",
            """{"version":1,"template":"full","projectDir":"/proj","containerName":"och-x","lastSession":"ses_legacy"}""");
        var store = new JsonStateStore(fs);

        Assert.Equal("ses_legacy", store.Load("/proj").Value?.LastSession);

        store.Save("/proj", State());

        Assert.False(fs.FileExists("/proj/.och/state.json"));
        Assert.False(fs.DirectoryExists("/proj/.och"));
        Assert.True(fs.FileExists(Path.Combine(store.StateDirectory("/proj"), "state.json")));
    }

    [Fact]
    public void Forget_RemovesBothLocations()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        fs.AddDirectory("/proj/.och");
        fs.AddFile("/proj/.och/state.json", "{}");
        var store = new JsonStateStore(fs);
        store.Save("/proj", State());

        store.Delete("/proj");

        Assert.False(fs.DirectoryExists("/proj/.och"));
        Assert.False(fs.FileExists(Path.Combine(store.StateDirectory("/proj"), "state.json")));
    }
}
