using Och.Application.Models;
using Och.Cli;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class CliRunnerSessionTests
{
    private static (CliRunner runner, FakeFileSystem fs, StubConfigStore config, FakeStateStore state, FakeContainerRuntime runtime, StringWriter outw, StringWriter errw) Create()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var config = new StubConfigStore(fs);
        var state = new FakeStateStore();
        var runtime = new FakeContainerRuntime();
        var outw = new StringWriter();
        var errw = new StringWriter();
        var runner = new CliRunner(fs, config, state, outw, errw, runtime: runtime);
        return (runner, fs, config, state, runtime, outw, errw);
    }

    [Fact]
    public void SuccessfulRun_PersistsCapturedSessionId()
    {
        var (runner, _, _, state, runtime, _, _) = Create();
        runtime.CaptureOutput = """[{"id":"ses_captured"}]""";

        Assert.Equal(ExitCodes.Ok, runner.Run(["/proj"]));

        var saved = state.Load("/proj").Value;
        Assert.NotNull(saved);
        Assert.Equal("ses_captured", saved!.LastSession);
        Assert.Equal("full", saved.Template);
    }

    [Fact]
    public void SecondRun_ResumesPersistedSession()
    {
        var (runner, _, _, state, runtime, _, _) = Create();
        state.Set("/proj", new ProjectState
        {
            Template = "full",
            ProjectDir = "/proj",
            ContainerName = "och-x",
            LastSession = "ses_stored",
        });
        runtime.CaptureOutput = """[{"id":"ses_stored"}]""";

        Assert.Equal(ExitCodes.Ok, runner.Run(["/proj"]));

        Assert.Equal(["opencode", "--session", "ses_stored"], runtime.FinalRun!.Command);
    }

    [Fact]
    public void NewFlag_StartsFreshButCapturesNewId()
    {
        var (runner, _, _, state, runtime, _, _) = Create();
        state.Set("/proj", new ProjectState
        {
            Template = "full",
            ProjectDir = "/proj",
            ContainerName = "och-x",
            LastSession = "ses_stored",
        });
        runtime.CaptureOutput = """[{"id":"ses_brandnew"}]""";

        Assert.Equal(ExitCodes.Ok, runner.Run(["/proj", "--new"]));

        Assert.Equal(["opencode"], runtime.FinalRun!.Command);
        Assert.Equal("ses_brandnew", state.Load("/proj").Value!.LastSession);
    }

    [Fact]
    public void Forget_RemovesState()
    {
        var (runner, _, _, state, _, _, _) = Create();
        state.Set("/proj", new ProjectState
        {
            Template = "full",
            ProjectDir = "/proj",
            ContainerName = "och-x",
        });

        Assert.Equal(ExitCodes.Ok, runner.Run(["forget", "/proj"]));
        Assert.Null(state.Load("/proj").Value);
    }
}
