using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>
/// Named volumes must be scoped to the project (hash), never shared between projects that
/// happen to use the same template, and legacy template-scoped volumes are adopted once.
/// </summary>
public sealed class VolumeScopingTests
{
    private static Template TemplateWithVolume(string volumeName, string target) => new()
    {
        Name = "unity",
        Image = new TemplateImage { Base = "img:1" },
        Mounts = [new TemplateMount { Source = "${PROJECT}", Target = "/workspace/main" }],
        Volumes = [new TemplateVolume { Name = volumeName, Target = target }],
    };

    private static RunOptions Options(string project = "/proj") => new()
    {
        ProjectDir = project,
        TemplateName = "unity",
        Uid = 1000,
        Gid = 1000,
    };

    [Fact]
    public void VolumeName_IncludesProjectHash_NotTemplateName()
    {
        var name = ProjectIdentity.VolumeName("/proj", "unity-home");

        Assert.Equal($"och-{ProjectIdentity.Hash("/proj")}-unity-home", name);
        Assert.DoesNotContain("unity-unity-home", name);
    }

    [Fact]
    public void VolumeName_DiffersPerProject_ForSameTemplate()
    {
        Assert.NotEqual(
            ProjectIdentity.VolumeName("/a", "cache"),
            ProjectIdentity.VolumeName("/b", "cache"));
    }

    [Fact]
    public void Assemble_UsesProjectScopedVolumeName()
    {
        var fs = new FakeFileSystem();
        var sut = new RunProject(fs, new StubConfigStore(fs));

        var spec = sut.Assemble(TemplateWithVolume("cache", "/home/opencode/.cache"), null, Options("/proj"), "img:1").Value;

        var vol = Assert.Single(spec.Mounts, m => m.Target == "/home/opencode/.cache");
        Assert.Equal(ProjectIdentity.VolumeName("/proj", "cache"), vol.VolumeName);
    }

    [Fact]
    public async Task Pipeline_CreatesProjectScopedVolume()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var runtime = new FakeContainerRuntime();
        var pipe = new RunPipeline(runtime, new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));

        await pipe.ExecuteAsync(TemplateWithVolume("cache", "/c"), null, Options("/proj"), allowPull: false);

        Assert.Contains(ProjectIdentity.VolumeName("/proj", "cache"), runtime.Volumes);
    }

    [Fact]
    public async Task Pipeline_AdoptsLegacyVolume_WhenScopedVolumeIsNew()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var runtime = new FakeContainerRuntime();
        var legacy = ProjectIdentity.LegacyVolumeName("unity", "cache");
        runtime.ExistingVolumes.Add(legacy);
        var pipe = new RunPipeline(runtime, new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));

        await pipe.ExecuteAsync(TemplateWithVolume("cache", "/c"), null, Options("/proj"), allowPull: false);

        var copy = Assert.Single(runtime.VolumeCopies);
        Assert.Equal(legacy, copy.From);
        Assert.Equal(ProjectIdentity.VolumeName("/proj", "cache"), copy.To);
    }

    [Fact]
    public async Task Pipeline_DoesNotAdopt_WhenScopedVolumeAlreadyExists()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var runtime = new FakeContainerRuntime();
        runtime.ExistingVolumes.Add(ProjectIdentity.LegacyVolumeName("unity", "cache"));
        runtime.ExistingVolumes.Add(ProjectIdentity.VolumeName("/proj", "cache"));
        var pipe = new RunPipeline(runtime, new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));

        await pipe.ExecuteAsync(TemplateWithVolume("cache", "/c"), null, Options("/proj"), allowPull: false);

        Assert.Empty(runtime.VolumeCopies);
    }
}
