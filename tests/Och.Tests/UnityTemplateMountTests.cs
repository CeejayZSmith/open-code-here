using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>
/// The unity template is self-contained: only the Unity project's source folders are shared
/// with the host; Library/Temp/Logs and IDE/tool output stay in och volumes, so the host can
/// open the project in the Unity Editor while the container builds.
/// </summary>
public sealed class UnityTemplateMountTests
{
    private static readonly string[] ExpectedSynced =
    [
        "/workspace/main/Assets",
        "/workspace/main/CHANGELOG.md",
        "/workspace/main/LICENSE.md",
        "/workspace/main/Packages",
        "/workspace/main/ProjectSettings",
        "/workspace/main/ProjectVersion.txt",
        "/workspace/main/README.md",
        "/workspace/main/UserSettings",
    ];

    private static RunProject Create(out FakeFileSystem fs)
    {
        fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        // Every optional file exists in this fixture.
        foreach (var f in new[] { "ProjectVersion.txt", "README.md", "LICENSE.md", "CHANGELOG.md", ".gitignore" })
        {
            fs.AddFile("/proj/" + f);
        }

        return new RunProject(fs, new StubConfigStore(fs));
    }

    private static Template UnityTemplate() => new()
    {
        Name = "unity",
        Image = new TemplateImage { Base = "ubuntu:24.04" },
        Project = new ProjectLayout
        {
            ManageGitIgnore = true,
            Synced =
            [
                new ProjectSyncMount { Path = "Assets" },
                new ProjectSyncMount { Path = "Packages" },
                new ProjectSyncMount { Path = "ProjectSettings" },
                new ProjectSyncMount { Path = "UserSettings" },
                new ProjectSyncMount { Path = "ProjectVersion.txt", Type = ProjectSyncType.File },
                new ProjectSyncMount { Path = "README.md", Type = ProjectSyncType.File },
                new ProjectSyncMount { Path = "LICENSE.md", Type = ProjectSyncType.File },
                new ProjectSyncMount { Path = "CHANGELOG.md", Type = ProjectSyncType.File },
                new ProjectSyncMount { Path = ".gitignore", Type = ProjectSyncType.File, Readonly = true },
            ],
            Private =
            [
                new ProjectPrivateVolume { Path = "Library" },
                new ProjectPrivateVolume { Path = "obj" },
            ],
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
    public void OnlySyncedPathsComeFromTheHost()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var hostSources = spec.Mounts
            .Where(m => m.Source is not null)
            .Select(m => (Source: m.Source!, m.Target))
            .ToList();

        Assert.DoesNotContain(hostSources, s => s.Source == "/proj");
        Assert.All(hostSources, s => Assert.StartsWith("/proj/", s.Source));
        Assert.Equal(
            [".gitignore", "Assets", "CHANGELOG.md", "LICENSE.md", "Packages", "ProjectSettings", "ProjectVersion.txt", "README.md", "UserSettings"],
            hostSources
                .Select(s => s.Target["/workspace/main/".Length..])
                .OrderBy(t => t, StringComparer.Ordinal)
                .ToArray());
    }

    [Fact]
    public void WorkspaceMainIsAVolume_NotTheProject()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var main = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main");
        Assert.Equal(ProjectIdentity.VolumeName("/proj", "main"), main.VolumeName);
        Assert.Null(main.Source);
    }

    [Fact]
    public void LibraryIsAPrivateVolume()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var library = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main/private/Library");
        Assert.Equal(ProjectIdentity.VolumeName("/proj", "private-Library"), library.VolumeName);
        Assert.Null(library.Source);
    }

    [Fact]
    public void SyncedFoldersAreWritable_ExceptGitignore()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        Assert.False(Assert.Single(spec.Mounts, m => m.Target == "/workspace/main/Assets").Readonly);
        Assert.True(Assert.Single(spec.Mounts, m => m.Target == "/workspace/main/.gitignore").Readonly);
    }

    [Fact]
    public void ShallowestMountsComeFirst_SoChildrenOverlayTheRoot()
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
    public void MissingSyncedFolders_AreCreatedOnHost_ButMissingFilesAreSkipped()
    {
        var sut = Create(out _);
        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        var directories = spec.Mounts.Where(m => m.Source is not null && !m.Target.EndsWith(".md", StringComparison.Ordinal)
            && !m.Target.EndsWith(".txt", StringComparison.Ordinal) && !m.Target.EndsWith("ignore", StringComparison.Ordinal));
        Assert.All(directories, m => Assert.True(m.Create));
        Assert.DoesNotContain(spec.Mounts, m => m.Target == "/workspace/main/THIRD PARTY NOTICES.md");
    }

    [Fact]
    public void OptionalMissingFile_IsNotMounted()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var sut = new RunProject(fs, new StubConfigStore(fs));

        var spec = sut.Assemble(UnityTemplate(), null, Options(), "img").Value;

        Assert.DoesNotContain(spec.Mounts, m => m.Target == "/workspace/main/ProjectVersion.txt");
        Assert.Contains(spec.Mounts, m => m.Target == "/workspace/main/Assets" && m.Create);
    }
}
