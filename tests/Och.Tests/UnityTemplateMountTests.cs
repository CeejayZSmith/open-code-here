using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>
/// The unity template shares only the Unity project's own folders; Library/Temp/Logs etc. are
/// container-only (empty host dirs), so the host can keep the project open in the Editor.
/// </summary>
public sealed class UnityTemplateMountTests
{
    private static RunProject Create(out FakeFileSystem fs)
    {
        fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        fs.AddFile("/proj/ProjectVersion.txt", "m_EditorVersion: 6000.0.23f1\n");
        return new RunProject(fs, new StubConfigStore(fs));
    }

    private static Template UnityTemplate() => new()
    {
        Name = "unity",
        Image = new TemplateImage { Base = "ubuntu:24.04" },
        Project = new ProjectLayout
        {
            ManageGitIgnore = true,
            Shared =
            [
                new ProjectSharedPath { Path = "Assets" },
                new ProjectSharedPath { Path = "Packages" },
                new ProjectSharedPath { Path = "ProjectSettings" },
                new ProjectSharedPath { Path = "ProjectVersion.txt", Type = ProjectSharedType.File },
            ],
            Private = ["Library", "Temp", "Logs", "obj", "Build", "Builds"],
        },
    };

    private static RunOptions Options() => new()
    {
        ProjectDir = "/proj",
        TemplateName = "unity",
        Uid = 1000,
        Gid = 1000,
    };

    [Fact]
    public void ProjectRootIsOneVolume()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var main = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main");
        Assert.Equal(ProjectIdentity.VolumeName("/proj", "main"), main.VolumeName);
        Assert.Null(main.Source);
    }

    [Fact]
    public void OnlyTheUnityProjectFoldersComeFromTheHost()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var host = spec.Mounts
            .Where(m => m.Source is not null && m.Source!.StartsWith("/proj/", StringComparison.Ordinal))
            .Select(m => (m.Source!, m.Target))
            .OrderBy(s => s.Target, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(
            [
                ("/proj/Assets", "/workspace/main/Assets"),
                ("/proj/Packages", "/workspace/main/Packages"),
                ("/proj/ProjectSettings", "/workspace/main/ProjectSettings"),
                ("/proj/ProjectVersion.txt", "/workspace/main/ProjectVersion.txt"),
            ],
            host.Select(h => (h.Item1, h.Item2)).ToList());
    }

    [Fact]
    public void PrivateFoldersAreEmptyHostDirsUnderOchData()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var library = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main/Library");
        Assert.Null(library.VolumeName);
        Assert.True(library.Create);
        Assert.StartsWith(Path.Combine(fs_data, "och", "projects"), library.Source);
        Assert.NotEqual("/proj/Library", library.Source);
    }

    [Fact]
    public void SharedAndPrivatePathsDoNotOverlap()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var targets = spec.Mounts.Select(m => m.Target).ToList();
        Assert.Equal(targets.Count, targets.Distinct().Count());
    }

    [Fact]
    public void MountsAreOrderedShallowestFirst()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var depths = spec.Mounts
            .Where(m => m.Target.StartsWith("/workspace/main", StringComparison.Ordinal))
            .Select(m => m.Target.Count(c => c == '/'))
            .ToList();
        Assert.Equal(depths.OrderBy(d => d), depths);
    }

    [Fact]
    public void MissingProjectVersionFileIsNotMounted()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var sut = new RunProject(fs, new StubConfigStore(fs));

        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        Assert.DoesNotContain(spec.Mounts, m => m.Target == "/workspace/main/ProjectVersion.txt");
        Assert.Contains(spec.Mounts, m => m.Target == "/workspace/main/Assets" && m.Create);
    }

    private static readonly string fs_data = new FakeFileSystem().DataDirectory;
}
