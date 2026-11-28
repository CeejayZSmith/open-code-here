using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>Shared paths are host binds; private paths are empty container-only dirs.</summary>
public sealed class ProjectLayoutTests
{
    private static RunProject Create(out FakeFileSystem fs)
    {
        fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        return new RunProject(fs, new StubConfigStore(fs));
    }

    private static Template Template(ProjectLayout layout) => new()
    {
        Name = "unity",
        Image = new TemplateImage { Base = "img:1" },
        Project = layout,
    };

    private static RunOptions Options(string project = "/proj") => new()
    {
        ProjectDir = project,
        TemplateName = "unity",
        Uid = 1000,
        Gid = 1000,
    };

    [Fact]
    public void PrivatePathsMapToEmptyHostDirs()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(Template(new ProjectLayout { Private = ["Temp"] }), null, Options(), "img").Value;

        var temp = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main/Temp");
        Assert.True(temp.Create);
        Assert.Null(temp.VolumeName);
        Assert.EndsWith(Path.Combine("och", "projects", ProjectIdentity.Hash("/proj"), "private", "Temp"), temp.Source);
    }

    [Fact]
    public void DashInProjectNameGivesAStablePrivateDirName()
    {
        Assert.Equal("My-Game-Temp", ProjectDirectory.PrivateName("./My Game/Temp/"));
    }

    [Fact]
    public void SharedChildOfPrivatePath_IsMountedAfterIt()
    {
        var sut = Create(out _);
        var layout = new ProjectLayout
        {
            Shared = [new ProjectSharedPath { Path = "Assets" }],
            Private = ["Library"],
        };

        var spec = sut.Assemble(Template(layout), null, Options(), "img").Value;

        var targets = spec.Mounts.Select(m => m.Target).ToList();
        Assert.True(targets.IndexOf("/workspace/main/Library") > targets.IndexOf("/workspace/main/Assets"));
    }

    [Fact]
    public async Task PipelineCreatesTheProjectVolume_NotPerPrivateVolumes()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var runtime = new FakeContainerRuntime();
        var pipe = new RunPipeline(runtime, new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));

        await pipe.ExecuteAsync(Template(new ProjectLayout { Private = ["Library", "Temp"] }), null, Options(), allowPull: false);

        Assert.Contains(ProjectIdentity.VolumeName("/proj", "main"), runtime.Volumes);
        Assert.DoesNotContain(runtime.Volumes, v => v.Contains("private-"));
    }

    [Fact]
    public async Task CleanExit_RemovesUnusedEmptyPrivateDirs()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var pipe = new RunPipeline(new FakeContainerRuntime(), new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));

        await pipe.ExecuteAsync(Template(new ProjectLayout { Private = ["Temp"] }), null, Options(), allowPull: false);

        var temp = Path.Combine(fs.DataDirectory, "och", "projects", ProjectIdentity.Hash("/proj"), "private", "Temp");
        Assert.False(fs.DirectoryExists(temp));
    }

    [Fact]
    public async Task CleanExit_KeepsPrivateDirsThatWereUsed()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var pipe = new RunPipeline(new FakeContainerRuntime(), new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));
        var layout = new ProjectLayout { Private = ["Temp"] };
        var temp = Path.Combine(fs.DataDirectory, "och", "projects", ProjectIdentity.Hash("/proj"), "private", "Temp");

        // Simulate the toolchain writing into the container-only dir during the run.
        fs.AddDirectory(temp);
        fs.AddFile(Path.Combine(temp, "cache.bin"));

        await pipe.ExecuteAsync(Template(layout), null, Options(), allowPull: false);

        Assert.True(fs.DirectoryExists(temp));
    }

    [Fact]
    public void SharedFilesAreOptional()
    {
        var sut = Create(out _);
        var layout = new ProjectLayout
        {
            Shared = [new ProjectSharedPath { Path = "ProjectVersion.txt", Type = ProjectSharedType.File }],
        };

        var spec = sut.Assemble(Template(layout), null, Options(), "img").Value;

        Assert.DoesNotContain(spec.Mounts, m => m.Target == "/workspace/main/ProjectVersion.txt");
    }

    [Fact]
    public void GitIgnoreAddsOnlyMissingEntries()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        fs.AddFile("/proj/.gitignore", "build/\n/Temp\n");

        var added = GitIgnore.EnsureEntries(fs, "/proj", ["/Temp", "*.pem"]);

        var lines = fs.ReadAllText("/proj/.gitignore").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(1, added);
        Assert.Equal(1, lines.Count(l => l == "/Temp"));
        Assert.Contains("*.pem", lines);
    }
}
