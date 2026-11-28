using Och.Core.Abstractions;
using Och.Core.Config;
using Och.Core.OpenCode;
using Och.Core.Projects;
using Och.Core.Results;

namespace Och.Tests;

internal sealed class FakeProjectStore(Project? project = null) : IProjectStore
{
    public Project? Saved { get; private set; }

    public Project Project { get; } = project ?? new Project(
        "/project",
        new ProjectConfig { ProjectId = "abc" },
        new ProjectState());

    public Result<Project> Open(string projectDirectory) => Result<Project>.Ok(Project);

    public Result<bool> SaveState(Project project, ProjectState state)
    {
        Saved = project with { State = state };
        return Result<bool>.Ok(true);
    }
}

internal sealed class FakeConfigStore : IOchConfigStore
{
    public SecretInputs Result { get; set; } = new(null, null, null);

    public SecretInputs Ensure() => Result;
}

internal sealed class FakeRuntime : IContainerRuntime
{
    public OpenCodeRun? Described { get; private set; }

    public OpenCodeRun? Ran { get; private set; }

    public int ExitCode { get; set; }

    public string? LatestSession { get; set; }

    public Result<bool> OwnershipResult { get; set; } = Result<bool>.Ok(true);

    public IReadOnlyList<string> Describe(OpenCodeRun run)
    {
        Described = run;
        return ["docker", "run", "image", "arg with space"];
    }

    public Task<Result<bool>> EnsureVolumeOwnedAsync(OpenCodeRun run, CancellationToken cancellationToken) =>
        Task.FromResult(OwnershipResult);

    public Task<int> RunInteractiveAsync(OpenCodeRun run, CancellationToken cancellationToken)
    {
        Ran = run;
        return Task.FromResult(ExitCode);
    }

    public Task<string?> CaptureLatestSessionAsync(OpenCodeRun run, CancellationToken cancellationToken) =>
        Task.FromResult(LatestSession);
}

public sealed class OpenCodeRunnerTests
{
    private readonly FakeProjectStore _projects = new();
    private readonly FakeConfigStore _config = new();
    private readonly FakeRuntime _runtime = new();
    private readonly FakeEnvironment _environment = new();
    private readonly FakeFileSystem _files = new();
    private readonly TestCliWriter _writer = new();

    public OpenCodeRunnerTests()
    {
        _files.Directories.Add("/project");
        _files.Directories.Add("/project/.och");
    }

    private OpenCodeRunner Runner() =>
        new(_projects, _config, _runtime, _environment, _files, _writer);

    [Fact]
    public async Task MissingDirectory_IsUsageFailure()
    {
        var result = await Runner().RunAsync("/missing", false, false, CancellationToken.None);

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
    }

    [Fact]
    public async Task DryRun_PrintsQuotedCommandAndDoesNotRun()
    {
        var result = await Runner().RunAsync("/project", false, true, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(_runtime.Ran);
        Assert.Contains("'arg with space'", _writer.Out.ToString());
    }

    [Fact]
    public async Task SuccessfulRun_SavesCapturedSession()
    {
        _runtime.ExitCode = 0;
        _runtime.LatestSession = "ses_new";

        var result = await Runner().RunAsync("/project", false, false, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("ses_new", _projects.Saved!.State.LastSession);
    }

    [Fact]
    public async Task Resume_PassesStoredSession()
    {
        var project = new Project("/project", new ProjectConfig { ProjectId = "abc" }, new ProjectState { LastSession = "ses_old" });
        var runner = new OpenCodeRunner(new FakeProjectStore(project), _config, _runtime, _environment, _files, _writer);

        await runner.RunAsync("/project", false, false, CancellationToken.None);

        Assert.Equal("ses_old", _runtime.Ran!.SessionId);
    }

    [Fact]
    public async Task NewSession_DoesNotResume()
    {
        var project = new Project("/project", new ProjectConfig { ProjectId = "abc" }, new ProjectState { LastSession = "ses_old" });
        var runner = new OpenCodeRunner(new FakeProjectStore(project), _config, _runtime, _environment, _files, _writer);

        await runner.RunAsync("/project", true, false, CancellationToken.None);

        Assert.Null(_runtime.Ran!.SessionId);
    }

    [Fact]
    public async Task DockerFailure_SurfacesAsFailureAndDoesNotRun()
    {
        _runtime.OwnershipResult = Failure.MissingDependency("no docker");

        var result = await Runner().RunAsync("/project", false, false, CancellationToken.None);

        Assert.Equal(FailureKind.MissingDependency, result.Failure!.Value.Kind);
        Assert.Null(_runtime.Ran);
    }
}
