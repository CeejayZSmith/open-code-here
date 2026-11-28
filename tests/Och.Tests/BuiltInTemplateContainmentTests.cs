using System.Text.Json;
using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>
/// Guards the containment promise for every shipped template: only the project dir comes
/// from the host (outside och's own read-only config), and opencode's data/state/cache live
/// on named volumes so a stop/start of och resumes the same environment.
/// </summary>
public sealed class BuiltInTemplateContainmentTests
{
    public static IEnumerable<object[]> Templates() =>
        new[] { "full", "unity", "dotnet" }.Select(name => new object[] { name });

    private static Template Load(string name)
    {
        var root = FindRepoRoot();
        var file = Path.Combine(root, "templates", name, "template.json");
        var template = JsonSerializer.Deserialize(
            File.ReadAllText(file),
            OchJsonContext.Default.Template)!;
        return template with { Name = name, FolderPath = Path.GetDirectoryName(file) };
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void OnlyTheProjectIsVisibleFromTheHost(string name)
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var spec = new RunProject(fs, new StubConfigStore(fs)).Assemble(Load(name), null, Options(), "img:1").Value;

        var hostSources = spec.Mounts.Where(m => m.Source is not null).Select(m => m.Source!).ToList();
        if (name == "unity")
        {
            // Layout template: only listed paths under the project are shared.
            Assert.All(hostSources, s => Assert.StartsWith("/proj/", s));
        }
        else
        {
            Assert.Equal(["/proj"], hostSources);
        }
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void ProjectIsWritableAtWorkspaceMain(string name)
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var spec = new RunProject(fs, new StubConfigStore(fs)).Assemble(Load(name), null, Options(), "img:1").Value;

        var main = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main");
        if (name == "unity")
        {
            // Library/Temp/Logs live in an och volume under the project root.
            Assert.Null(main.Source);
            Assert.NotNull(main.VolumeName);
        }
        else
        {
            Assert.Equal("/proj", main.Source);
            Assert.False(main.Readonly);
        }

        Assert.All(
            spec.Mounts.Where(m => m.Target.StartsWith("/workspace/main", StringComparison.Ordinal) && m.Source is not null),
            m => Assert.False(m.Readonly));
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void OpencodeDataStateAndCacheAreNamedVolumes(string name)
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var spec = new RunProject(fs, new StubConfigStore(fs)).Assemble(Load(name), null, Options(), "img:1").Value;

        var volumes = spec.Mounts
            .Where(m => m.VolumeName is not null)
            .Select(m => (m.Target, Name: m.VolumeName!))
            .ToList();
        Assert.All(volumes, v => Assert.StartsWith(ProjectIdentity.Hash("/proj"), v.Name["och-".Length..]));

        if (name == "unity")
        {
            // unity's unity-home volume covers all of ~/.local in one go.
            return;
        }

        foreach (var wanted in new[]
                 {
                     "/home/opencode/.local/share/opencode",
                     "/home/opencode/.local/state",
                     "/home/opencode/.cache",
                 })
        {
            var owner = volumes.First(v => wanted == v.Target || wanted.StartsWith(v.Target.TrimEnd('/') + "/", StringComparison.Ordinal));
            Assert.NotNull(owner.Name);
        }
    }
    [Theory]
    [MemberData(nameof(Templates))]
    public void VolumeNamesAreScopedPerProject(string name)
    {
        var fs = new FakeFileSystem();
        var sut = new RunProject(fs, new StubConfigStore(fs));

        var a = sut.Assemble(Load(name), null, Options("/a"), "img:1").Value;
        var b = sut.Assemble(Load(name), null, Options("/b"), "img:1").Value;

        var volsA = a.Mounts.Where(m => m.VolumeName is not null).Select(m => m.VolumeName!).ToHashSet();
        var volsB = b.Mounts.Where(m => m.VolumeName is not null).Select(m => m.VolumeName!).ToHashSet();
        Assert.NotEmpty(volsA);
        Assert.Empty(volsA.Intersect(volsB));
    }

    private static RunOptions Options(string project = "/proj") => new()
    {
        ProjectDir = project,
        TemplateName = "full",
        Uid = 1000,
        Gid = 1000,
    };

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
