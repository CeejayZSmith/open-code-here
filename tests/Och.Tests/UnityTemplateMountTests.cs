using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class UnityTemplateMountTests
{
    private static readonly string[] ExpectedSubpaths =
        ["/workspace/main/Assets", "/workspace/main/Packages", "/workspace/main/ProjectSettings"];

    private static RunProject Create(out FakeFileSystem fs)
    {
        fs = new FakeFileSystem();
        return new RunProject(fs, new StubConfigStore(fs));
    }

    private static Template UnityTemplate() => new()
    {
        Name = "unity",
        Image = new TemplateImage { Base = "ubuntu:24.04" },
        Mounts =
        [
            new TemplateMount { Source = "${PROJECT}/Assets", Target = "/workspace/main/Assets", Create = true },
            new TemplateMount { Source = "${PROJECT}/ProjectSettings", Target = "/workspace/main/ProjectSettings", Create = true },
            new TemplateMount { Source = "${PROJECT}/Packages", Target = "/workspace/main/Packages", Create = true },
        ],
        Volumes =
        [
            new TemplateVolume { Name = "unity-home", Target = "/home/opencode/.local" },
            new TemplateVolume { Name = "unity-main", Target = "/workspace/main" },
        ],
    };

    private static RunOptions Options() => new()
    {
        ProjectDir = "/proj",
        TemplateName = "unity",
        Uid = 1000,
        Gid = 1000,
    };

    [Fact]
    public void OnlySourceSubfoldersAreBindMounted()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var binds = spec.Mounts.Where(m => m.Source is not null && m.Target.StartsWith("/workspace/main")).ToList();
        Assert.Equal(
            ExpectedSubpaths,
            binds.Select(m => m.Target).OrderBy(t => t, StringComparer.Ordinal).ToArray());
        Assert.All(binds, m => Assert.False(m.Readonly));
    }

    [Fact]
    public void WholeProjectIsNotBindMounted()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        // No bind mount of the project root itself.
        Assert.DoesNotContain(spec.Mounts, m => m.Source == "/proj");
    }

    [Fact]
    public void OnlyTheProjectRootAndThreeFoldersComeFromTheHost()
    {
        // Everything else in the project (Library, Temp, Logs, .och, ...) stays in och.
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var hostSources = spec.Mounts
            .Where(m => m.Source is not null && m.Source!.StartsWith("/proj", StringComparison.Ordinal))
            .Select(m => m.Source!)
            .ToList();

        Assert.Equal(
            ["/proj/Assets", "/proj/Packages", "/proj/ProjectSettings"],
            hostSources.OrderBy(s => s, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void NothingElseUnderWorkspaceMainIsBindMounted()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var underMain = spec.Mounts.Where(m => m.Target.StartsWith("/workspace/main", StringComparison.Ordinal)).ToList();
        Assert.Equal(
            ["/workspace/main", "/workspace/main/Assets", "/workspace/main/Packages", "/workspace/main/ProjectSettings"],
            underMain.Select(m => m.Target).OrderBy(t => t, StringComparer.Ordinal).ToArray());
        Assert.Equal("/proj/Assets", Assert.Single(spec.Mounts, m => m.Target == "/workspace/main/Assets").Source);
    }

    [Fact]
    public void WorkspaceMainIsAVolumeSoLibraryStaysOffHost()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var main = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main");
        Assert.NotNull(main.VolumeName);
        Assert.Null(main.Source);
        Assert.Equal(ProjectIdentity.VolumeName("/proj", "unity-main"), main.VolumeName);
    }

    [Fact]
    public void CreateFlagIsPropagated()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        Assert.All(
            spec.Mounts.Where(m => m.Target.StartsWith("/workspace/main/")),
            m => Assert.True(m.Create));
    }
}
