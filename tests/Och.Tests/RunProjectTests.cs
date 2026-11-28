using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class RunProjectTests
{
    private static (RunProject sut, FakeFileSystem fs, FakeConfigStore config) Create()
    {
        var fs = new FakeFileSystem();
        var config = new FakeConfigStore(fs);
        return (new RunProject(fs, config), fs, config);
    }

    private static RunOptions Options(string project = "/proj", string template = "full") => new()
    {
        ProjectDir = project,
        TemplateName = template,
        Uid = 1000,
        Gid = 1000,
    };

    private static Och.Application.Models.Template FullTemplate() => new()
    {
        Name = "full",
        Image = new TemplateImage { Base = "ghcr.io/anomalyco/opencode:latest" },
        Mounts = [new TemplateMount { Source = "${PROJECT}", Target = "/workspace/main", Readonly = false }],
    };

    [Fact]
    public void Assemble_MountsTemplateVolumes()
    {
        var (sut, _, _) = Create();
        var template = FullTemplate() with
        {
            Volumes = [new TemplateVolume { Name = "home", Target = "/home/opencode/.local" }],
        };
        var result = sut.Assemble(template, null, Options("/proj"), "img:1");

        var vol = Assert.Single(result.Value.Mounts, m => m.Target == "/home/opencode/.local");
        Assert.Equal(ProjectIdentity.VolumeName("/proj", "home"), vol.VolumeName);
        Assert.Null(vol.Source);
    }

    [Fact]
    public void Assemble_MountsProjectWritableAtWorkspaceMain()
    {
        var (sut, _, _) = Create();
        var result = sut.Assemble(FullTemplate(), null, Options(), "img:1");

        Assert.True(result.IsSuccess);
        var mount = Assert.Single(result.Value.Mounts, m => m.Target == "/workspace/main");
        Assert.Equal("/proj", mount.Source);
        Assert.False(mount.Readonly);
    }

    [Fact]
    public void Assemble_AppliesManagedAndProjectLabels()
    {
        var (sut, _, _) = Create();
        var result = sut.Assemble(FullTemplate(), null, Options("/proj"), "img:1");

        Assert.Equal("true", result.Value.Labels[RunProject.ManagedLabel]);
        Assert.Equal(ProjectIdentity.Hash("/proj"), result.Value.Labels[RunProject.ProjectLabel]);
    }

    [Fact]
    public void Assemble_UsesContainerNameFromProjectHash()
    {
        var (sut, _, _) = Create();
        var result = sut.Assemble(FullTemplate(), null, Options("/proj"), "img:1");

        Assert.Equal(ProjectIdentity.ContainerName("/proj"), result.Value.Name);
    }

    [Fact]
    public void Assemble_NewSession_HasNoResumeFlag()
    {
        var (sut, _, _) = Create();
        var opts = Options() with { NewSession = true };
        var result = sut.Assemble(FullTemplate(), null, opts, "img:1");

        Assert.Equal(["opencode"], result.Value.Command);
    }

    [Fact]
    public void Assemble_StoredSession_ResumesIt()
    {
        var (sut, _, _) = Create();
        var state = new ProjectState
        {
            Template = "full",
            ProjectDir = "/proj",
            ContainerName = "och-x",
            LastSession = "ses_abc",
        };
        var result = sut.Assemble(FullTemplate(), state, Options(), "img:1");

        Assert.Equal(["opencode", "--session", "ses_abc"], result.Value.Command);
    }

    [Fact]
    public void Assemble_ExplicitSession_OverridesStored()
    {
        var (sut, _, _) = Create();
        var state = new ProjectState
        {
            Template = "full",
            ProjectDir = "/proj",
            ContainerName = "och-x",
            LastSession = "ses_old",
        };
        var opts = Options() with { SessionId = "ses_new" };
        var result = sut.Assemble(FullTemplate(), state, opts, "img:1");

        Assert.Equal(["opencode", "--session", "ses_new"], result.Value.Command);
    }

    [Fact]
    public void Assemble_ExtraDirectories_AreReadOnlyExternals()
    {
        var (sut, _, _) = Create();
        var opts = Options() with { ExtraDirectories = ["/other/lib"] };
        var result = sut.Assemble(FullTemplate(), null, opts, "img:1");

        var ext = Assert.Single(result.Value.Mounts, m => m.Target == "/workspace/external/lib");
        Assert.Equal("/other/lib", ext.Source);
        Assert.True(ext.Readonly);
    }

    [Fact]
    public void Assemble_StoredExternals_ReusedWhenNoFlags()
    {
        var (sut, _, _) = Create();
        var state = new ProjectState
        {
            Template = "full",
            ProjectDir = "/proj",
            ContainerName = "och-x",
            Externals = [new ExternalMount { Source = "/x", Target = "/workspace/external/x" }],
        };
        var result = sut.Assemble(FullTemplate(), state, Options(), "img:1");

        Assert.Contains(result.Value.Mounts, m => m.Source == "/x");
    }

    [Fact]
    public void Assemble_MountsOchKeysReadOnly_WhenPresent()
    {
        var (sut, fs, _) = Create();
        fs.AddDirectory(Path.Combine(fs.ConfigDirectory, "keys"));
        var result = sut.Assemble(FullTemplate(), null, Options(), "img:1");

        var keys = Assert.Single(result.Value.Mounts, m => m.Target == "/run/och/keys");
        Assert.True(keys.Readonly);
    }

    [Fact]
    public void Assemble_DoesNotExposeProjectOchStateDirectory()
    {
        // .och/ (state + resume pointer) lives in the project; the agent must not see it
        // beyond the project root it is already mounted at.
        var (sut, _, _) = Create();
        var result = sut.Assemble(FullTemplate(), null, Options("/proj"), "img:1");

        Assert.DoesNotContain(result.Value.Mounts, m =>
            m.Source is not null && m.Source.StartsWith("/proj/.och", StringComparison.Ordinal));
    }
}
