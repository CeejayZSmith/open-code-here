using System.Text.Json;
using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>
/// Guards the containment promise for every shipped template: only the project's shared paths
/// come from the host (outside och's own read-only config), the project root is a volume, and
/// opencode's data/state/cache live on named volumes so a stop/start resumes the same state.
/// </summary>
public sealed class BuiltInTemplateContainmentTests
{
    private static readonly string OchData = new FakeFileSystem().DataDirectory;

    private static readonly object[][] TemplateRows =
        new[] { "full", "unity", "dotnet" }.Select(name => new object[] { name }).ToArray();

    public static IEnumerable<object[]> Templates() => TemplateRows;

    private static Template Load(string name)
    {
        var file = Path.Combine(FindRepoRoot(), "templates", name, "template.json");
        var template = JsonSerializer.Deserialize(File.ReadAllText(file), OchJsonContext.Default.Template)!;
        return template with { Name = name, FolderPath = Path.GetDirectoryName(file) };
    }

    private static ContainerRunSpec Assemble(string name, string project = "/proj")
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory(project);
        fs.AddDirectory(Path.Combine(project, "src"));
        var options = new RunOptions { ProjectDir = project, TemplateName = name, Uid = 1000, Gid = 1000 };
        return new RunProject(fs, new StubConfigStore(fs)).Assemble(Load(name), null, options, "img:1").Value;
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void OnlyTheProjectIsVisibleFromTheHost(string name)
    {
        var spec = Assemble(name);

        foreach (var mount in spec.Mounts.Where(m => m.Source is not null))
        {
            var source = mount.Source!;
            var fromProject = source == "/proj" || source.StartsWith("/proj/", StringComparison.Ordinal);
            var fromOchData = source.StartsWith(Path.Combine(OchData, "och", "projects"), StringComparison.Ordinal);
            Assert.True(fromProject || fromOchData,
                $"{name}: unexpected host path {source} -> {mount.Target}");
        }
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void WorkspaceMainIsAVolume(string name)
    {
        var spec = Assemble(name);

        // full/dotnet mount the whole project at /workspace/main (like the original `-v proj:/workspace/main`);
        // layout templates use an och volume there instead.
        var main = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main");
        if (Load(name).Project is null)
        {
            Assert.Equal("/proj", main.Source);
        }
        else
        {
            Assert.Equal(ProjectIdentity.VolumeName("/proj", "main"), main.VolumeName);
            Assert.Null(main.Source);
        }
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void OpencodeDataStateAndCacheAreNamedVolumes(string name)
    {
        var spec = Assemble(name);

        var volumes = spec.Mounts
            .Where(m => m.VolumeName is not null)
            .Select(m => (m.Target, Name: m.VolumeName!))
            .ToList();
        Assert.All(volumes, v => Assert.StartsWith(ProjectIdentity.Hash("/proj"), v.Name["och-".Length..]));

        // full/dotnet name each target; unity's unity-home covers all of ~/.local.
        if (Load(name).Project is not null)
        {
            return;
        }

        foreach (var wanted in new[] { "/home/opencode/.local/share/opencode", "/home/opencode/.local/state", "/home/opencode/.cache" })
        {
            Assert.Contains(volumes, v => wanted == v.Target || wanted.StartsWith(v.Target.TrimEnd('/') + "/", StringComparison.Ordinal));
        }
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void VolumeNamesAreScopedPerProject(string name)
    {
        var a = Assemble(name, "/a").Mounts.Where(m => m.VolumeName is not null).Select(m => m.VolumeName!).ToHashSet();
        var b = Assemble(name, "/b").Mounts.Where(m => m.VolumeName is not null).Select(m => m.VolumeName!).ToHashSet();

        Assert.NotEmpty(a);
        Assert.Empty(a.Intersect(b));
    }

    [Fact]
    public void UnitySharesOnlyTheUnityProjectFolders()
    {
        var spec = Assemble("unity");
        var shared = spec.Mounts
            .Where(m => m.Source is not null && m.Source!.StartsWith("/proj/", StringComparison.Ordinal))
            .Select(m => m.Target)
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(
            ["/workspace/main/Assets", "/workspace/main/Packages", "/workspace/main/ProjectSettings"],
            shared);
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
