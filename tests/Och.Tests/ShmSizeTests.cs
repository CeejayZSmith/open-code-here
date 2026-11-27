using Och.Application.Models;
using Och.Infrastructure.Docker;

namespace Och.Tests;

public sealed class ShmSizeTests
{
    [Fact]
    public void ShmSize_EmitsDockerFlag()
    {
        var spec = new ContainerRunSpec
        {
            Image = "img",
            Uid = 1,
            Gid = 1,
            ShmSize = "4g",
        };

        var args = DockerContainerRuntime.BuildRunArgs(spec, interactive: true);

        var i = args.IndexOf("--shm-size");
        Assert.True(i >= 0);
        Assert.Equal("4g", args[i + 1]);
    }

    [Fact]
    public void ShmSize_AbsentByDefault()
    {
        var spec = new ContainerRunSpec { Image = "img", Uid = 1, Gid = 1 };
        Assert.DoesNotContain("--shm-size", DockerContainerRuntime.BuildRunArgs(spec, interactive: true));
    }
}
