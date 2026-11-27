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
}
