using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>ProjectLayout templates keep everything but the listed paths out of the host.</summary>
public sealed class ProjectLayoutTests
{
    private static Template LayoutTemplate(ProjectLayout layout) => new()
    {
        Name = "unity",
        Image = new TemplateImage { Base = "img:1" },
        Project = layout,
    };

    private static RunProject Create(out FakeFileSystem fs)
    {
        fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        return new RunProject(fs, new StubConfigStore(fs));
    }

    private static RunOptions Options() => new()
    {
        ProjectDir = "/proj",
        TemplateName = "unity",
        Uid = 1000,
        Gid = 1000,
    };

    [Fact]
    public void PrivateVolumesAreNamespacedAndLiveUnderPrivate()
    {
        var sut = Create(out _);
        var template = LayoutTemplate(new ProjectLayout
        {
            Private =
            [
                new ProjectPrivateVolume { Path = "Library" },
                new ProjectPrivateVolume { Path = "UI Intensity", Name = "ui" },
            ],
        });

        var spec = sut.Assemble(template, null, Options(), "img").Value;

        Assert.Equal(
            ProjectIdentity.VolumeName("/proj", "private-Library"),
            spec.Mounts.Single(m => m.Target == "/workspace/main/private/Library").VolumeName);
        Assert.Equal(
            ProjectIdentity.VolumeName("/proj", "private-ui"),
            spec.Mounts.Single(m => m.Target == "/workspace/main/private/ui").VolumeName);
    }

    [Fact]
    public void GlobSyncPathsAreMirroredReadOnly()
    {
        var sut = Create(out var fs);
        fs.AddFile("/proj/MyGame.csproj");
        fs.AddFile("/proj/MyGame.slnx");
        fs.AddFile("/proj/notes.txt");

        var template = LayoutTemplate(new ProjectLayout
        {
            Synced = [new ProjectSyncMount { Path = "*.csproj" }],
        });

        var spec = sut.Assemble(template, null, Options(), "img").Value;

        var csproj = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main/MyGame.csproj");
        Assert.Equal("/proj/MyGame.csproj", csproj.Source);
        Assert.True(csproj.Readonly);
        Assert.DoesNotContain(spec.Mounts, m => m.Target.EndsWith("notes.txt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PipelineCreatesLayoutVolumes()
    {
        var fs = new FakeFileSystem();
        var template = LayoutTemplate(new ProjectLayout { Private = [new ProjectPrivateVolume { Path = "Library" }] });
        var runtime = new FakeContainerRuntime();
        var pipe = new RunPipeline(runtime, new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));

        await pipe.ExecuteAsync(template, null, Options(), allowPull: false);

        Assert.Contains(ProjectIdentity.VolumeName("/proj", "private-Library"), runtime.Volumes);
    }

    [Fact]
    public async Task PipelineWritesGitIgnore_ForLayoutTemplates()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        fs.AddFile("/proj/.gitignore", "build/\n");
        var template = LayoutTemplate(new ProjectLayout
        {
            ManageGitIgnore = true,
            Private = [new ProjectPrivateVolume { Path = "Library" }, new ProjectPrivateVolume { Path = "obj" }],
        });
        var pipe = new RunPipeline(new FakeContainerRuntime(), new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));

        await pipe.ExecuteAsync(template, null, Options(), allowPull: false);

        var text = fs.ReadAllText("/proj/.gitignore");
        Assert.StartsWith("build/", text);
        Assert.Contains("/Library", text);
        Assert.Contains("/obj", text);
    }

    [Fact]
    public async Task PipelineLeavesGitIgnoreAlone_ForLegacyTemplates()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var template = new Template
        {
            Name = "full",
            Image = new TemplateImage { Base = "img:1" },
            Mounts = [new TemplateMount { Source = "${PROJECT}", Target = "/workspace/main" }],
        };
        var pipe = new RunPipeline(new FakeContainerRuntime(), new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));

        await pipe.ExecuteAsync(template, null, Options(), allowPull: false);

        Assert.False(fs.FileExists("/proj/.gitignore"));
    }

    [Fact]
    public void GitIgnoreAddsOnlyMissingEntries()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        fs.AddFile("/proj/.gitignore", "build/\n/Library\n");

        var added = GitIgnore.EnsureEntries(fs, "/proj", ["/Library", "*.csproj"]);

        var lines = fs.ReadAllText("/proj/.gitignore").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(1, added);
        Assert.Equal(1, lines.Count(l => l == "/Library"));
        Assert.Contains("*.csproj", lines);
        Assert.StartsWith("build/", fs.ReadAllText("/proj/.gitignore"));
    }
}
