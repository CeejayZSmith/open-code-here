using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>
/// The dotnet template shares <c>src</c> (everything the agent writes there is the host's, as
/// decided) and keeps root-level build output (bin/obj/TestResults/artifacts) container-only.
/// </summary>
public sealed class DotnetTemplateMountTests
{
    private static readonly string OchData = new FakeFileSystem().DataDirectory;

    private static RunProject Create(out FakeFileSystem fs)
    {
        fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        fs.AddDirectory("/proj/src/App");
        fs.AddFile("/proj/src/App/Program.cs");
        return new RunProject(fs, new StubConfigStore(fs));
    }

    private static Template DotnetTemplate()
    {
        var file = Path.Combine(FindRepoRoot(), "templates", "dotnet", "template.json");
        var template = System.Text.Json.JsonSerializer.Deserialize(
            File.ReadAllText(file), OchJsonContext.Default.Template)!;
        return template with { Name = "dotnet", FolderPath = Path.GetDirectoryName(file) };
    }

    private static RunOptions Options() => new()
    {
        ProjectDir = "/proj",
        TemplateName = "dotnet",
        Uid = 1000,
        Gid = 1000,
    };

    [Fact]
    public void SourcesAreShared_EverythingElseIsContainerOnly()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(DotnetTemplate(), null, Options(), "img").Value;

        Assert.Equal("/proj/src", Assert.Single(spec.Mounts, m => m.Target == "/workspace/main/src").Source);
        Assert.Equal(ProjectIdentity.VolumeName("/proj", "main"), Assert.Single(spec.Mounts, m => m.Target == "/workspace/main").VolumeName);

        foreach (var folder in new[] { "bin", "obj", "TestResults", "artifacts" })
        {
            var mount = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main/" + folder);
            Assert.Null(mount.VolumeName);
            Assert.StartsWith(Path.Combine(OchData, "och", "projects"), mount.Source);
            Assert.NotEqual("/proj/" + folder, mount.Source);
        }
    }

    [Fact]
    public void NestedBuildOutputUnderSrcIsShared()
    {
        // Per the agreed rule: a shared folder is shared wholesale; src/bin is the host's.
        var sut = Create(out _);
        var spec = sut.Assemble(DotnetTemplate(), null, Options(), "img").Value;

        Assert.DoesNotContain(
            spec.Mounts,
            m => m.Target.StartsWith("/workspace/main/src/", StringComparison.Ordinal));
    }

    [Fact]
    public void GitIgnore_GetsPrivatePaths()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var pipe = new RunPipeline(new FakeContainerRuntime(), new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));

        pipe.ExecuteAsync(DotnetTemplate(), null, Options(), allowPull: false).GetAwaiter().GetResult();

        var text = fs.ReadAllText("/proj/.gitignore");
        Assert.Contains("/bin", text);
        Assert.Contains("/obj", text);
    }

    [Fact]
    public void PrivatePathUnderASharedFolderIsDropped_SharedWins()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        fs.AddDirectory("/proj/src/bin");
        var sut = new RunProject(fs, new StubConfigStore(fs));
        var template = DotnetTemplate() with
        {
            Project = new ProjectLayout
            {
                Shared = [new ProjectSharedPath { Path = "src" }],
                Private = ["src/bin"],
            },
        };

        var spec = sut.Assemble(template, null, Options(), "img").Value;

        Assert.DoesNotContain(spec.Mounts, m => m.Target == "/workspace/main/src/bin");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "och.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }
}
