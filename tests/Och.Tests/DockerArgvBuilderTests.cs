using Och.Core.Config;
using Och.Core.OpenCode;
using Och.Core.Results;
using Och.Host.Docker;

namespace Och.Tests;

public sealed class DockerArgvBuilderTests
{
    private static OpenCodeRun Run(string? session = null, SecretInputs? secrets = null) => new()
    {
        Image = OpenCodeRun.DefaultImage,
        ProjectDirectory = "/home/me/project",
        ContainerName = "och-abc",
        VolumeName = "och-abc-data",
        Uid = 1000,
        Gid = 1001,
        SessionId = session,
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
        Assert.Equal("/home/me/project:/workspace", argv[Array.IndexOf(argv.ToArray(), "-v") + 1]);
    }

    [Fact]
    public void Run_MountsSecretsOnlyWhenPresent()
    {
        var without = DockerArgvBuilder.Run(Run());
        Assert.DoesNotContain("--env-file", without);
        Assert.Single(without, a => a.EndsWith(":/workspace"));

        var with = DockerArgvBuilder.Run(Run(secrets: new SecretInputs("/cfg/opencode.json", "/cfg/keys", "/cfg/secrets.env")));
        Assert.Contains("/cfg/opencode.json:/och/.config/opencode/opencode.json:ro", with);
        Assert.Contains("/cfg/keys:/run/och/keys:ro", with);
        Assert.Contains("--env-file", with);
        Assert.Contains("/cfg/secrets.env", with);
    }

    [Fact]
    public void Run_PassesSessionOnlyWhenResuming()
    {
        Assert.DoesNotContain("--session", DockerArgvBuilder.Run(Run()));

        var argv = DockerArgvBuilder.Run(Run("ses_123"));
        Assert.Equal("--session", argv[^2]);
        Assert.Equal("ses_123", argv[^1]);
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
}
