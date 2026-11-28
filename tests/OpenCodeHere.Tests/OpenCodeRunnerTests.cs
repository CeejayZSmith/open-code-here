using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.OpenCode;
using OpenCodeHere.Core.Projects;
using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Tests;

internal sealed class FakeProjectStore : IProjectStore
{
    public Project Project { get; } = new("/project", new ProjectConfig { ProjectId = "abc" });

    public Result<Project> Open(string projectDirectory) => Result<Project>.Ok(Project);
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
    private readonly FakeConfigStore _config = new();
    private readonly FakeRuntime _runtime = new();
    private readonly FakeEnvironment _environment = new();
    private readonly FakeFileSystem _files = new();
    private readonly TestCliWriter _writer = new();

    public OpenCodeRunnerTests()
    {
        _files.Directories.Add("/project");
        _files.Directories.Add("/project/.och");
        _environment.Variables["TERM"] = "screen";
    }

    private OpenCodeRunner Runner() =>
        new(new FakeProjectStore(), _config, _runtime, _environment, _files, _writer);

    [Fact]
    public async Task MissingDirectory_IsUsageFailure()
    {
        var result = await Runner().RunAsync("/missing", dryRun: false, CancellationToken.None);

        Assert.Equal(FailureKind.Usage, result.Failure!.Value.Kind);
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
