using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.OpenCode;
using OpenCodeHere.Core.Projects;
using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Tests;

internal sealed class FakeProjectStore : IProjectStore
{
    public Project Project { get; } = new("/project", new ProjectConfig { ProjectId = "abc" });

    public bool Initialized { get; set; } = true;

    public int InitCount { get; private set; }

    public bool Exists(string projectDirectory) => Initialized;

    public Result<Project> Init(string projectDirectory)
    {
        InitCount++;
        Initialized = true;
        return Result<Project>.Ok(Project);
    }

    public Result<Project> Open(string projectDirectory) =>
        Initialized ? Result<Project>.Ok(Project) : Failure.NotInitialized(projectDirectory);
}

internal sealed class FakeConfigStore : IOpenCodeHereConfigStore
{
    public SecretInputs Result { get; set; } = new(null, null, null);

    public SecretInputs Ensure() => Result;
}

internal sealed class FakeRuntime : IContainerRuntime
{
    public OpenCodeRun? Ran { get; private set; }

    public int ExitCode { get; set; }

    public Result<bool> OwnershipResult { get; set; } = Result<bool>.Ok(true);

    public IReadOnlyList<string> Describe(OpenCodeRun run) => ["docker", "run", "image", "arg with space"];

    public Task<Result<bool>> EnsureVolumeOwnedAsync(OpenCodeRun run, CancellationToken cancellationToken) =>
        Task.FromResult(OwnershipResult);

    public Task<int> RunInteractiveAsync(OpenCodeRun run, CancellationToken cancellationToken)
    {
        Ran = run;
        return Task.FromResult(ExitCode);
    }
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
        _environment.Variables["TERM"] = "screen";
    }

    private OpenCodeRunner Runner() =>
        new(_projects, _config, _runtime, _environment, _files, _writer);

    [Fact]
    public async Task MissingDirectory_IsUsageFailure()
    {
        var result = await Runner().RunAsync("/missing", dryRun: false, CancellationToken.None);

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
    }

    [Fact]
    public async Task UninitializedProject_IsRefusedWithoutRunning()
    {
        _projects.Initialized = false;

        var result = await Runner().RunAsync("/project", dryRun: false, CancellationToken.None);

        Assert.Equal(FailureKind.NotInitialized, result.Failure!.Value.Kind);
        Assert.Contains("och init /project", result.Failure!.Value.Message);
        Assert.Null(_runtime.Ran);
    }

    [Fact]
    public void Init_CreatesProject()
    {
        _projects.Initialized = false;

        var result = Runner().Init("/project");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _projects.InitCount);
        Assert.Contains("Initialized", _writer.Out.ToString());
    }

    [Fact]
    public void Init_OnInitializedProject_DoesNothing()
    {
        var result = Runner().Init("/project");

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _projects.InitCount);
        Assert.Contains("already", _writer.Err.ToString());
    }

    [Fact]
    public async Task DryRun_PrintsQuotedCommandAndDoesNotRun()
    {
        var result = await Runner().RunAsync("/project", dryRun: true, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(_runtime.Ran);
        Assert.Contains("'arg with space'", _writer.Out.ToString());
    }

    [Fact]
    public async Task Run_BuildsRunFromProjectAndHost()
    {
        _runtime.ExitCode = 0;

        var result = await Runner().RunAsync("/project", dryRun: false, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var run = _runtime.Ran!;
        Assert.Equal(ProjectId.ContainerName("abc"), run.ContainerName);
        Assert.Equal(ProjectId.VolumeName("abc"), run.VolumeName);
        Assert.Equal(1000, run.Uid);
        Assert.Equal("screen", run.Environment["TERM"]);
    }

    [Fact]
    public async Task NonZeroExit_IsFailure()
    {
        _runtime.ExitCode = 1;

        var result = await Runner().RunAsync("/project", dryRun: false, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
    }

    [Fact]
    public async Task DockerFailure_SurfacesAsFailureAndDoesNotRun()
    {
        _runtime.OwnershipResult = Failure.MissingDependency("no docker");

        var result = await Runner().RunAsync("/project", dryRun: false, CancellationToken.None);

        Assert.Equal(FailureKind.MissingDependency, result.Failure!.Value.Kind);
        Assert.Null(_runtime.Ran);
    }
}
