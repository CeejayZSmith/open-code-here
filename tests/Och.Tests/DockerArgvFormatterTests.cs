using Och.Application.Models;
using Och.Application.Services;
using Och.Cli.DryRun;

namespace Och.Tests;

public sealed class DockerArgvFormatterTests
{
    private static ContainerRunSpec BaseSpec() => new()
    {
        Image = "ghcr.io/anomalyco/opencode:latest",
        Name = "och-abc",
        Command = ["opencode"],
        Uid = 1000,
        Gid = 1000,
        Mounts =
        [
            new ContainerMount { Source = "/proj", Target = "/workspace/main" },
            new ContainerMount { Source = "/ext", Target = "/workspace/external/ext", Readonly = true },
        ],
        Labels = new Dictionary<string, string>
        {
            [RunProject.ManagedLabel] = "true",
            [RunProject.ProjectLabel] = "abc",
        },
    };

    [Fact]
    public void FormatsFullTemplateArgv()
    {
        var argv = DockerArgvFormatter.FormatRun(BaseSpec());

        Assert.Equal(
            "docker run --rm -it --user 1000:1000 -e HOME=/home/opencode -w /workspace/main --name och-abc " +
            "--label och.managed=true --label och.project=abc " +
            "-v /proj:/workspace/main -v /ext:/workspace/external/ext:ro " +
            "ghcr.io/anomalyco/opencode:latest opencode",
            argv);
    }

    [Fact]
    public void IncludesSessionFlagWhenResuming()
    {
        var spec = BaseSpec() with { Command = ["opencode", "--session", "ses_1"] };
        var argv = DockerArgvFormatter.FormatRun(spec);
        Assert.EndsWith("opencode --session ses_1", argv);
    }

    [Fact]
    public void ReadonlyMountsGetRo()
    {
        var argv = DockerArgvFormatter.FormatRun(BaseSpec());
        Assert.Contains("/workspace/external/ext:ro", argv);
        Assert.DoesNotContain("/workspace/main:ro", argv);
    }
}
