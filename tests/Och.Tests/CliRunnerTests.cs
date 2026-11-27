using Och.Application.Models;
using Och.Cli;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class CliRunnerTests
{
    private static (CliRunner runner, FakeFileSystem fs, StubConfigStore config, FakeStateStore state, StringWriter outw, StringWriter errw) Create()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var config = new StubConfigStore(fs);
        var state = new FakeStateStore();
        var outw = new StringWriter();
        var errw = new StringWriter();
        return (new CliRunner(fs, config, state, outw, errw), fs, config, state, outw, errw);
    }

    [Fact]
    public void Help_ExitsZeroAndPrintsUsage()
    {
        var (runner, _, _, _, outw, _) = Create();
        Assert.Equal(ExitCodes.Ok, runner.Run(["help"]));
        Assert.Contains("USAGE", outw.ToString());
    }

    [Fact]
    public void Version_ExitsZero()
    {
        var (runner, _, _, _, outw, _) = Create();
        Assert.Equal(ExitCodes.Ok, runner.Run(["version"]));
        Assert.Contains("och", outw.ToString());
    }

    [Fact]
    public void UnknownOption_ExitsUsage()
    {
        var (runner, _, _, _, _, errw) = Create();
        Assert.Equal(ExitCodes.Usage, runner.Run(["--bogus"]));
        Assert.Contains("unknown option", errw.ToString());
    }

    [Fact]
    public void MissingProjectDir_ExitsUsage()
    {
        var (runner, _, _, _, _, errw) = Create();
        Assert.Equal(ExitCodes.Usage, runner.Run(["/nonexistent"]));
        Assert.Contains("not found", errw.ToString());
    }

    [Fact]
    public void DryRun_PrintsDockerArgv()
    {
        var (runner, _, _, _, outw, _) = Create();
        var exit = runner.Run(["/proj", "--dry-run"]);

        Assert.Equal(ExitCodes.Ok, exit);
        var argv = outw.ToString();
        Assert.StartsWith("docker run --rm -it", argv);
        Assert.Contains("-v /proj:/workspace/main", argv);
        Assert.Contains("ghcr.io/anomalyco/opencode:latest opencode", argv);
        Assert.DoesNotContain("--session", argv);
    }

    [Fact]
    public void DryRun_ResumeSession_AddsSessionFlag()
    {
        var (runner, _, _, state, outw, _) = Create();
        state.Set("/proj", new ProjectState
        {
            Template = "full",
            ProjectDir = "/proj",
            ContainerName = "och-x",
            LastSession = "ses_stored",
        });

        Assert.Equal(ExitCodes.Ok, runner.Run(["/proj", "--dry-run"]));
        Assert.Contains("opencode --session ses_stored", outw.ToString());
    }

    [Fact]
    public void DryRun_NewSession_IgnoresStored()
    {
        var (runner, _, _, state, outw, _) = Create();
        state.Set("/proj", new ProjectState
        {
            Template = "full",
            ProjectDir = "/proj",
            ContainerName = "och-x",
            LastSession = "ses_stored",
        });

        Assert.Equal(ExitCodes.Ok, runner.Run(["/proj", "--new", "--dry-run"]));
        var argv = outw.ToString();
        Assert.EndsWith("opencode\n", argv);
        Assert.DoesNotContain("ses_stored", argv);
    }

    [Fact]
    public void UnknownTemplate_ExitsUsage()
    {
        var (runner, _, _, _, _, errw) = Create();
        Assert.Equal(ExitCodes.Usage, runner.Run(["/proj", "--template", "nope"]));
        Assert.Contains("not found", errw.ToString());
    }
}
