using Och.Application.Models;
using Och.Application.Services;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class RunPipelineTests
{
    private static (RunPipeline pipe, FakeContainerRuntime runtime) Create(FakeFileSystem fs)
    {
        var runtime = new FakeContainerRuntime();
        var runProject = new RunProject(fs, new StubConfigStore(fs));
        return (new RunPipeline(runtime, new FakeImageRegistry(), fs, runProject), runtime);
    }

    private static RunOptions Options(bool dryRun = false) => new()
    {
        ProjectDir = "/proj",
        TemplateName = "unity",
        Uid = 1000,
        Gid = 1000,
        DryRun = dryRun,
    };

    private static Template TemplateWithSetup(params SetupStep[] steps) => new()
    {
        Name = "unity",
        Image = new TemplateImage { Base = "och-unity:1" },
        Mounts = [new TemplateMount { Source = "${PROJECT}", Target = "/workspace/main" }],
        Setup = steps,
    };

    [Fact]
    public async Task Setup_SkippedWhenIfMissingSucceeds()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var (pipe, runtime) = Create(fs);
        runtime.OneShotExit = _ => 0; // both the probe and the run "succeed"

        var template = TemplateWithSetup(
            new SetupStep { IfMissing = "command -v unity", Run = "install-unity" });

        var outcome = await pipe.ExecuteAsync(template, null, Options(), allowPull: false);

        Assert.True(outcome.IsSuccess);
        // Only the probe ran; the install step was skipped.
        var shCmds = runtime.OneShots.Select(s => s.Command[^1]).ToList();
        Assert.Contains("command -v unity", shCmds);
        Assert.DoesNotContain("install-unity", shCmds);
    }

    [Fact]
    public async Task Setup_RunsWhenIfMissingFails()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var (pipe, runtime) = Create(fs);
        // Probe (command -v unity) fails, so the install runs and succeeds.
        runtime.OneShotExit = s => s.Command[^1] == "command -v unity" ? 1 : 0;

        var template = TemplateWithSetup(
            new SetupStep { IfMissing = "command -v unity", Run = "install-unity" });

        var outcome = await pipe.ExecuteAsync(template, null, Options(), allowPull: false);

        Assert.True(outcome.IsSuccess);
        Assert.Contains("install-unity", runtime.OneShots.Select(s => s.Command[^1]));
    }

    [Fact]
    public async Task Setup_FailureStopsPipeline()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var (pipe, runtime) = Create(fs);
        runtime.OneShotExit = _ => 7;

        var template = TemplateWithSetup(new SetupStep { Run = "boom" });

        var outcome = await pipe.ExecuteAsync(template, null, Options(), allowPull: false);

        Assert.False(outcome.IsSuccess);
        Assert.Null(runtime.FinalRun);
    }

    [Fact]
    public async Task DryRun_DoesNotRunContainer()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var (pipe, runtime) = Create(fs);

        var outcome = await pipe.ExecuteAsync(TemplateWithSetup(), null, Options(dryRun: true), allowPull: false);

        Assert.True(outcome.IsSuccess);
        Assert.Null(runtime.FinalRun);
        Assert.NotNull(outcome.RunSpec);
    }

    [Fact]
    public async Task License_SkippedWhenAlreadyActive()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var (pipe, runtime) = Create(fs);
        runtime.OneShotExit = _ => 0; // check succeeds -> already licensed

        var template = TemplateWithSetup() with
        {
            License = new LicenseSpec { Mode = "personal", Check = "test -s lic", Activate = "activate" },
        };

        var outcome = await pipe.ExecuteAsync(template, null, Options(), allowPull: false);

        Assert.True(outcome.IsSuccess);
        Assert.DoesNotContain("activate", runtime.OneShots.Select(s => s.Command[^1]));
    }

    [Fact]
    public async Task License_ActivationFailureIsWarningNotFatal()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var (pipe, runtime) = Create(fs);
        // check fails (1), activation fails (1)
        runtime.OneShotExit = _ => 1;

        var template = TemplateWithSetup() with
        {
            License = new LicenseSpec { Mode = "personal", Check = "test -s lic", Activate = "activate" },
        };

        var outcome = await pipe.ExecuteAsync(template, null, Options(), allowPull: false);

        Assert.True(outcome.IsSuccess);
        Assert.NotNull(runtime.FinalRun);
    }
}
