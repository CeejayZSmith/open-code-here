using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.OpenCode;
using OpenCodeHere.Application.Docker;

namespace OpenCodeHere.Tests;

public sealed class DockerArgvBuilderTests
{
    private static OpenCodeRun Run(SecretInputs? secrets = null) => new()
    {
        Image = OpenCodeRun.DefaultImage,
        ProjectDirectory = "/home/me/project",
        ContainerName = "och-abc",
        VolumeName = "och-abc-data",
        Uid = 1000,
        Gid = 1001,
        Secrets = secrets ?? new SecretInputs(null, null, null),
        Environment = new Dictionary<string, string> { ["TERM"] = "xterm-256color" },
    };

    [Fact]
    public void Run_HasIsolationFlagsAndNoDockerSocket()
    {
        var argv = DockerArgvBuilder.Run(Run());

        Assert.Equal(["--rm", "-it"], argv.Skip(2).Take(2));
        Assert.Contains("--user", argv);
        Assert.Contains("1000:1001", argv);
        Assert.Contains("--security-opt", argv);
        Assert.Contains("no-new-privileges", argv);
        Assert.DoesNotContain(argv, a => a.Contains("docker.sock"));
        Assert.Contains("/home/me/project:/workspace", argv);
    }

    [Fact]
    public void Run_MountsSecretsOnlyWhenPresent()
    {
        var without = DockerArgvBuilder.Run(Run());
        Assert.DoesNotContain("--env-file", without);

        var with = DockerArgvBuilder.Run(Run(new SecretInputs("/cfg/opencode.json", "/cfg/keys", "/cfg/secrets.env")));
        Assert.Contains("/cfg/opencode.json:/och/.config/opencode/opencode.json:ro", with);
        Assert.Contains("/cfg/keys:/run/och/keys:ro", with);
        Assert.Contains("--env-file", with);
        Assert.Contains("/cfg/secrets.env", with);
    }

    [Fact]
    public void Run_MountsBaselineAsSystemConfig()
    {
        var argv = DockerArgvBuilder.Run(Run(new SecretInputs(null, null, null, "/cfg/baseline/opencode.json")));

        Assert.Contains("/cfg/baseline/opencode.json:/etc/opencode/opencode.json:ro", argv);
    }

    [Fact]
    public void Run_WithoutBaseline_MountsNoSystemConfig()
    {
        Assert.DoesNotContain(DockerArgvBuilder.Run(Run()), a => a.Contains("/etc/opencode/"));
    }

    [Fact]
    public void Run_ForcesOpencodeEntrypointForTheStockImage()
    {
        var argv = DockerArgvBuilder.Run(Run());

        var index = Array.IndexOf(argv.ToArray(), "--entrypoint");
        Assert.True(index >= 0);
        Assert.Equal("opencode", argv[index + 1]);
    }

    [Fact]
    public void Run_MountsTemplateAgentsFileGlobally()
    {
        var argv = DockerArgvBuilder.Run(Run() with { AgentsFile = "/tmp/t/unity/AGENTS.md" });

        Assert.Contains("/tmp/t/unity/AGENTS.md:/och/.config/opencode/AGENTS.md:ro", argv);
    }

    [Fact]
    public void Run_WithoutAgentsFile_MountsNothing()
    {
        Assert.DoesNotContain(DockerArgvBuilder.Run(Run()), a => a.Contains("AGENTS.md"));
    }

    [Fact]
    public void Run_PassesShmSizeOnlyWhenSet()
    {
        Assert.DoesNotContain("--shm-size", DockerArgvBuilder.Run(Run()));

        var argv = DockerArgvBuilder.Run(Run() with { ShmSize = "1g" });
        var index = Array.IndexOf(argv.ToArray(), "--shm-size");
        Assert.True(index >= 0);
        Assert.Equal("1g", argv[index + 1]);
    }

    [Fact]
    public void Exec_AttachesToTheNamedContainer()
    {
        var argv = DockerArgvBuilder.Exec(Run(), ["unity", "auth", "login"]);

        Assert.Equal(["docker", "exec", "-it", "och-abc", "unity", "auth", "login"], argv);
    }

    [Fact]
    public void Run_MountsAdditionalDirectoriesReadOnly()
    {
        var argv = DockerArgvBuilder.Run(Run() with
        {
            ReadOnlyMounts = [new ReadOnlyMount("/home/me/source", "/additional/source")],
        });

        Assert.Contains("/home/me/source:/additional/source:ro", argv);
    }

    [Fact]
    public void Run_WithoutAdditionalDirectories_MountsNone()
    {
        Assert.DoesNotContain(DockerArgvBuilder.Run(Run()), a => a.Contains("/additional/"));
    }

    [Fact]
    public void Run_LeavesTemplateImagesOwnEntrypoint()
    {
        var argv = DockerArgvBuilder.Run(Run() with { Image = "och-template-unity", UseImageEntrypoint = true });

        Assert.DoesNotContain("--entrypoint", argv);
        Assert.Contains("och-template-unity", argv);
    }

    [Fact]
    public void Run_RunsAStandaloneServerAfterTheImage()
    {
        // Stock image: --standalone follows the image so it reaches the opencode entrypoint.
        var stock = DockerArgvBuilder.Run(Run());
        var stockImage = Array.IndexOf(stock.ToArray(), OpenCodeRun.DefaultImage);
        Assert.True(stockImage >= 0);
        Assert.Equal("--standalone", stock[stockImage + 1]);

        // Template image: its entrypoint forwards "$@" to opencode.
        var template = DockerArgvBuilder.Run(Run() with { Image = "och-template-unity", UseImageEntrypoint = true });
        var templateImage = Array.IndexOf(template.ToArray(), "och-template-unity");
        Assert.Equal("--standalone", template[templateImage + 1]);
    }

    [Fact]
    public void Ownership_OverridesEntrypointAndRunsAsRoot()
    {
        var argv = DockerArgvBuilder.Ownership(Run());

        Assert.Contains("0:0", argv);
        Assert.Contains("--entrypoint", argv);
        Assert.Contains("sh", argv);
        Assert.Contains(argv, a => a.Contains("chown -R 1000:1001 /och"));
    }

    [Fact]
    public void Ownership_RunsOncePerVolume()
    {
        var argv = DockerArgvBuilder.Ownership(Run());
        var script = argv[argv.Count - 1];

        // Guarded by a marker so the root step happens once, not on every command.
        Assert.Contains(".och-prepared", script);
        Assert.Contains("chown -R 1000:1001 /och", script);
    }
}
