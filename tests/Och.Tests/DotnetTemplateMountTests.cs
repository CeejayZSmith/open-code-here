using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>
/// The dotnet template deliberately uses the default (whole-project) mount: .NET projects
/// often need folders at the root (configs, Directory.Build.props, NuGet.config, ...) that a
/// fixed shared/private layout would hide. Only NuGet + opencode state are container-owned.
/// </summary>
public sealed class DotnetTemplateMountTests
{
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

    private static ContainerRunSpec Assemble()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        return new RunProject(fs, new StubConfigStore(fs)).Assemble(DotnetTemplate(), null, Options(), "img").Value;
    }

    [Fact]
    public void WholeProjectIsMountedWritable()
    {
        var spec = Assemble();

        var main = Assert.Single(spec.Mounts, m => m.Target == "/workspace/main");
        Assert.Equal("/proj", main.Source);
        Assert.False(main.Readonly);
        Assert.Null(main.VolumeName);
    }

    [Fact]
    public void NoProjectLayout_SoRootFilesAndFoldersStayVisible()
    {
        Assert.Null(DotnetTemplate().Project);
        Assert.DoesNotContain(Assemble().Mounts, m => m.Target.StartsWith("/workspace/main/", StringComparison.Ordinal));
    }

    [Fact]
    public void NugetAndOpencodeStatePersistOnVolumes()
    {
        var spec = Assemble();

        foreach (var target in new[] { "/home/opencode/.nuget", "/home/opencode/.local/share/opencode", "/home/opencode/.local/state", "/home/opencode/.cache" })
        {
            var mount = Assert.Single(spec.Mounts, m => m.Target == target);
            Assert.NotNull(mount.VolumeName);
        }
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
