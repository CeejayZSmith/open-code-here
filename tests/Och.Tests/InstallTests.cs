using Och.Application.Services;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class InstallTests
{
    private static (Install install, FakeFileSystem fs, StubConfigStore config) Create()
    {
        var fs = new FakeFileSystem();
        var config = new StubConfigStore(fs);
        return (new Install(config, fs), fs, config);
    }

    [Fact]
    public void Install_SeedsWithoutModifyPath()
    {
        var (install, fs, _) = Create();
        var result = install.Execute(modifyPath: false);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.PathRcUpdated);
        Assert.False(fs.FileExists(Path.Combine(fs.HomeDirectory, ".profile")));
    }

    [Fact]
    public void ModifyPath_AddsGuardedBlock()
    {
        var (install, fs, _) = Create();
        var result = install.Execute(modifyPath: true);

        Assert.True(result.IsSuccess);
        var profile = Path.Combine(fs.HomeDirectory, ".profile");
        Assert.Equal(profile, result.Value.PathRcUpdated);
        var content = fs.ReadAllText(profile);
        Assert.Contains(".local/bin", content);
        Assert.Contains("case \":$PATH:\"", content);
    }

    [Fact]
    public void ModifyPath_IsIdempotent()
    {
        var (install, fs, _) = Create();
        install.Execute(modifyPath: true);
        var profile = Path.Combine(fs.HomeDirectory, ".profile");
        var afterFirst = fs.ReadAllText(profile);

        var second = install.Execute(modifyPath: true);

        Assert.Null(second.Value.PathRcUpdated);
        Assert.Equal(afterFirst, fs.ReadAllText(profile));
    }

    [Fact]
    public void ModifyPath_PreservesExistingRcContent()
    {
        var (install, fs, _) = Create();
        var profile = Path.Combine(fs.HomeDirectory, ".profile");
        fs.AddFile(profile, "export EDITOR=vim\n");

        install.Execute(modifyPath: true);

        var content = fs.ReadAllText(profile);
        Assert.StartsWith("export EDITOR=vim\n", content);
        Assert.Contains(".local/bin", content);
    }
}
