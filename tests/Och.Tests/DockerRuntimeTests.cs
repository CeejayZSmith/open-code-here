using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Infrastructure.Docker;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class DockerContainerRuntimeTests
{
    [Fact]
    public void BuildRunArgs_FullTemplate()
    {
        var spec = new ContainerRunSpec
        {
            Image = "ghcr.io/anomalyco/opencode:latest",
            Name = "och-abc",
            Command = ["opencode"],
            Uid = 1000,
            Gid = 1000,
            Mounts = [new ContainerMount { Source = "/proj", Target = "/workspace/main" }],
            Labels = new Dictionary<string, string>
            {
                ["och.managed"] = "true",
                ["och.project"] = "abc",
            },
        };

        var args = DockerContainerRuntime.BuildRunArgs(spec, interactive: true);

        Assert.Equal(
            [
                "run", "--rm", "-it", "--user", "1000:1000", "-e", "HOME=/home/opencode",
                "-w", "/workspace/main", "--name", "och-abc",
                "--label", "och.managed=true", "--label", "och.project=abc",
                "-v", "/proj:/workspace/main",
                "ghcr.io/anomalyco/opencode:latest", "opencode",
            ],
            args);
    }

    [Fact]
    public void BuildRunArgs_ReadOnlyAndVolumeMounts()
    {
        var spec = new ContainerRunSpec
        {
            Image = "img",
            Uid = 1,
            Gid = 1,
            Mounts =
            [
                new ContainerMount { Source = "/ext", Target = "/workspace/external/ext", Readonly = true },
                new ContainerMount { VolumeName = "och-vol", Target = "/data" },
            ],
        };

        var args = DockerContainerRuntime.BuildRunArgs(spec, interactive: false);

        Assert.Contains("/ext:/workspace/external/ext:ro", args);
        Assert.Contains("och-vol:/data", args);
        Assert.DoesNotContain("-it", args);
    }

    [Fact]
    public void BuildRunArgs_EnvAndEnvFile()
    {
        var spec = new ContainerRunSpec
        {
            Image = "img",
            Uid = 1,
            Gid = 1,
            EnvFile = "/home/u/.config/och/secrets.env",
            Environment = new Dictionary<string, string> { ["FOO"] = "bar" },
        };

        var args = DockerContainerRuntime.BuildRunArgs(spec, interactive: false);

        AssertContainsSequence(args, ["--env-file", "/home/u/.config/och/secrets.env"]);
        AssertContainsSequence(args, ["-e", "FOO=bar"]);
    }

    [Fact]
    public async Task EnsureVolume_CreatesWhenMissing()
    {
        var runner = new RecordingProcessRunner(
            ("volume inspect", new ProcessResult(1, "", "no such volume")),
            ("volume create", new ProcessResult(0, "name", "")));
        var runtime = new DockerContainerRuntime(runner);

        var result = await runtime.EnsureVolumeAsync("v1", new Dictionary<string, string> { ["och.managed"] = "true" });

        Assert.True(result.IsSuccess);
        Assert.Contains(runner.Calls, c => c.Arguments.Contains("create"));
    }

    [Fact]
    public async Task RemoveManaged_FiltersByLabelNotName()
    {
        var runner = new RecordingProcessRunner(
            ("ps ls", new ProcessResult(0, "c1\nc2", "")),
            ("rm -f", new ProcessResult(0, "", "")),
            ("volume ls", new ProcessResult(0, "", "")),
            ("image ls", new ProcessResult(0, "", "")));
        var runtime = new DockerContainerRuntime(runner);

        var result = await runtime.RemoveManagedAsync(
            new Dictionary<string, string> { ["och.managed"] = "true" },
            ManagedResource.All);

        Assert.True(result.IsSuccess);
        Assert.Contains("c1", result.Value);
        Assert.Contains("c2", result.Value);
    }

    private static void AssertContainsSequence(System.Collections.Generic.List<string> actual, IReadOnlyList<string> expected)
    {
        for (var i = 0; i + expected.Count <= actual.Count; i++)
        {
            var match = true;
            for (var j = 0; j < expected.Count; j++)
            {
                if (actual[i + j] != expected[j])
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                return;
            }
        }

        Assert.Fail($"expected sequence not found: {string.Join(' ', expected)} in [{string.Join(' ', actual)}]");
    }
}

public sealed class DockerImageRegistryTests
{
    [Fact]
    public void BuildTag_ChangesWithDockerfileAndBase()
    {
        var fs = new Fakes.FakeFileSystem();
        var dockerfile = "/tpl/Dockerfile";
        fs.AddFile(dockerfile, "FROM ubuntu:24.04\n");
        var registry = new DockerImageRegistry(new RecordingProcessRunner(), fs);
        var template = new Template { Name = "unity", Image = new TemplateImage { Base = "ubuntu:24.04" } };

        var tag1 = registry.BuildTag(template, "/tpl", dockerfile);
        fs.WriteAllText(dockerfile, "FROM ubuntu:24.04\nRUN echo hi\n");
        var tag2 = registry.BuildTag(template, "/tpl", dockerfile);

        Assert.StartsWith("och-unity:", tag1);
        Assert.NotEqual(tag1, tag2);
    }
}
