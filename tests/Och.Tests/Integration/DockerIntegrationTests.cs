using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Infrastructure.Docker;
using Och.Infrastructure.Io;
using Och.Infrastructure.Process;

namespace Och.Tests.Integration;

/// <summary>
/// Opt-in integration tests that hit real Docker. Enabled with <c>OCH_TEST_DOCKER=1</c>.
/// </summary>
[Trait("Category", "Integration")]
public sealed class DockerIntegrationTests
{
    private static bool Enabled => Environment.GetEnvironmentVariable("OCH_TEST_DOCKER") == "1";

    [SkippableFact]
    public async Task Docker_IsAvailable()
    {
        Skip.IfNot(Enabled, "set OCH_TEST_DOCKER=1 to run");
        var runtime = new DockerContainerRuntime(new ProcessRunner());

        var result = await runtime.IsAvailableAsync();

        Assert.True(result.IsSuccess);
        Assert.True(result.Value, "docker daemon should be reachable");
    }

    [SkippableFact]
    public async Task Volume_CreateAndRemove_ByLabel()
    {
        Skip.IfNot(Enabled, "set OCH_TEST_DOCKER=1 to run");
        var runtime = new DockerContainerRuntime(new ProcessRunner());
        var labels = new Dictionary<string, string>
        {
            ["och.managed"] = "true",
            ["och.project"] = "integration-test",
            ["och.test"] = Guid.NewGuid().ToString("N"),
        };
        var name = $"och-it-{Guid.NewGuid():N}";

        var created = await runtime.EnsureVolumeAsync(name, labels);
        Assert.True(created.IsSuccess);

        var removed = await runtime.RemoveManagedAsync(labels, ManagedResource.Volumes);
        Assert.True(removed.IsSuccess);
        Assert.Contains(name, removed.Value);
    }

    [SkippableFact]
    public async Task RunOneShot_EchoesAndReturnsZero()
    {
        Skip.IfNot(Enabled, "set OCH_TEST_DOCKER=1 to run");
        var runtime = new DockerContainerRuntime(new ProcessRunner());
        var fs = new PhysicalFileSystem();

        var spec = new ContainerRunSpec
        {
            Image = "alpine:3.20",
            Command = ["sh", "-c", "echo hi"],
            Uid = UserIds.Uid,
            Gid = UserIds.Gid,
            Interactive = false,
        };

        var result = await runtime.RunOneShotAsync(spec);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
    }

    [SkippableFact]
    public async Task UnityImage_NewVolume_DoesNotSeedImageContentIntoBindFolders()
    {
        Skip.IfNot(Enabled, "set OCH_TEST_DOCKER=1 to run");
        var runtime = new DockerContainerRuntime(new ProcessRunner());
        var tag = $"och-it-unity-seed-{Guid.NewGuid():N}"[..40];
        var volume = $"och-it-unity-vol-{Guid.NewGuid():N}"[..40];

        // Old recipe: /workspace/main comes straight out of the image (that content gets
        // copied into a new volume). New recipe: it is empty apart from the three synced
        // folders, i.e. no Library/install leftovers can end up in the container's copy.
        var oldRecipe = """
            FROM alpine:3.20
            RUN mkdir -p /workspace/main/Assets /workspace/main/Library \
                && touch /workspace/main/Assets/ProjectVersion.txt /workspace/main/Library/x
            """;
        var newRecipe = File.ReadAllText(Path.Combine(FindRepoRoot(), "templates", "unity", "Dockerfile"));

        try
        {
            foreach (var (label, dockerfile) in new[] { ("old", oldRecipe), ("new", newRecipe) })
            {
                var iterTag = $"{tag}-{label}";
                var iterVolume = $"{volume}-{label}";
                var dir = Directory.CreateTempSubdirectory($"och-it-{label}-");
                File.WriteAllText(Path.Combine(dir.FullName, "Dockerfile"), dockerfile);

                // Legacy builder: the mode that seeds a new volume by copying the image
                // content at the mount point, which is what the assertion observes.
                var builtResult = await new ProcessRunner().RunAsync(new ProcessSpec("docker",
                    ["build", "-t", iterTag, "-f", Path.Combine(dir.FullName, "Dockerfile"), dir.FullName]) with
                {
                    Environment = new Dictionary<string, string> { ["DOCKER_BUILDKIT"] = "0" },
                });
                Assert.True(builtResult.IsSuccess && builtResult.Value.Succeeded,
                    $"build failed: {(builtResult.IsSuccess ? builtResult.Value.StdErr : builtResult.Error)}");
                dir.Delete(recursive: true);

                // Seed a fresh volume from the image only (no host binds in the way), so both
                // the seeding and the resulting tree are observable on hosts where nested
                // mounts under the volume don't show the bind layer.
                await runtime.EnsureVolumeAsync(iterVolume, new Dictionary<string, string> { ["och.managed"] = "true" });
                var probeSpec = new ContainerRunSpec
                {
                    Image = iterTag,
                    Uid = UserIds.Uid,
                    Gid = UserIds.Gid,
                    Interactive = false,
                    Mounts = [new ContainerMount { VolumeName = iterVolume, Target = "/workspace/main" }],
                    Command = ["sh", "-c", "ls -A /workspace/main; echo ---; ls -A /workspace/main/Assets"],
                };

                var seeded = await runtime.CaptureAsync(probeSpec);
                Assert.True(seeded.IsSuccess, seeded.Error);

                if (label == "old")
                {
                    Assert.Contains("ProjectVersion.txt", seeded.Value);
                    Assert.Contains("Library", seeded.Value);
                }
                else
                {
                    var (main, assets) = SplitMainAndAssets(seeded.Value);
                    Assert.Equal(["Assets", "Packages", "ProjectSettings"], main);
                    Assert.Empty(assets);
                }

                await new ProcessRunner().RunAsync(new ProcessSpec("docker", ["volume", "rm", "-f", iterVolume]));
                await new ProcessRunner().RunAsync(new ProcessSpec("docker", ["image", "rm", "-f", iterTag]));
            }
        }
        finally
        {
            foreach (var v in new[] { volume + "-old", volume + "-new" })
            {
                await new ProcessRunner().RunAsync(new ProcessSpec("docker", ["volume", "rm", "-f", v]));
            }

            foreach (var t in new[] { tag + "-old", tag + "-new" })
            {
                await new ProcessRunner().RunAsync(new ProcessSpec("docker", ["image", "rm", "-f", t]));
            }
        }
    }

    private static (string[] Main, string[] Assets) SplitMainAndAssets(string output)
    {
        var parts = output.Split("---\n");
        static string[] Lines(string s) => s
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l != "---")
            .ToArray();

        return (Lines(parts[0]), parts.Length > 1 ? Lines(parts[1]) : []);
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
