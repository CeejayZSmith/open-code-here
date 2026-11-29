using OpenCodeHere.Core.OpenCode;
using OpenCodeHere.Core.Results;
using OpenCodeHere.Application.Process;

namespace OpenCodeHere.Application.Docker;

public sealed class DockerContainerRuntime : IContainerRuntime
{
    private const string MissingDocker =
        "Docker is required but was not found on PATH. Install Docker: https://docs.docker.com/engine/install/";

    public IReadOnlyList<string> Describe(OpenCodeRun run) => DockerArgvBuilder.Run(run);

    /// <summary>
    /// Makes the project volume usable by the run user.
    /// </summary>
    /// <remarks>
    /// A fresh Docker volume is root-owned and only root can change that, so this is the one
    /// place <c>och</c> runs a container as root — it chowns the volume and nothing else.
    /// The steps, in order:
    /// <list type="number">
    ///   <item>Run the ownership one-shot, which no-ops when <c>.och-prepared</c> exists.</item>
    ///   <item>Probe, as the run user, that HOME and the config/data directories are writable.</item>
    ///   <item>If the probe fails the marker was lying (for example a root-owned <c>.config</c>
    ///     left by an older run), so drop the marker, chown again, and probe once more.</item>
    /// </list>
    /// TODO: this is a state machine spread over four process launches with ignored results in
    /// the repair path. It works and is covered by manual testing, but it should become a single
    /// template-driven "prepare" script with explicit exit codes rather than shell fragments.
    /// </remarks>
    public Task<Result<bool>> EnsureVolumeOwnedAsync(OpenCodeRun run, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            if (!DockerAvailable())
            {
                return Result<bool>.Fail(Failure.MissingDependency(MissingDocker));
            }

            var result = ProcessRunner.Run(DockerArgvBuilder.Ownership(run));
            if (result.ExitCode != 0)
            {
                return Result<bool>.Fail(Failure.Generic(
                    $"could not prepare volume '{run.VolumeName}': {result.StdErr.Trim()}"));
            }

            // Verify what the container actually needs: a writable HOME *and* writable
            // config/data directories, which a partially-created volume can lack.
            var probe = ProcessRunner.Run(DockerArgvBuilder.VolumeIsPrepared(run));
            if (probe.StdOut.Contains("prepared", StringComparison.Ordinal))
            {
                return Result<bool>.Ok(true);
            }

            // The marker made the prep script a no-op, but the volume is still unusable
            // (for example a root-owned .config from an older run). Clear it and redo the
            // full recursive chown once.
            ProcessRunner.Run(DockerArgvBuilder.ForgetPrepared(run));
            ProcessRunner.Run(DockerArgvBuilder.Ownership(run));

            probe = ProcessRunner.Run(DockerArgvBuilder.VolumeIsPrepared(run));
            return probe.StdOut.Contains("prepared", StringComparison.Ordinal)
                ? Result<bool>.Ok(true)
                : Result<bool>.Fail(Failure.Generic(
                    $"volume '{run.VolumeName}' is not writable by uid {run.Uid}: {probe.StdErr.Trim()}{Environment.NewLine}"
                    + "Run 'och destroy --volumes' to recreate it."));
        }, cancellationToken);

    public Task<int> RunInteractiveAsync(OpenCodeRun run, CancellationToken cancellationToken) =>
        Task.Run(() => ProcessRunner.Run(DockerArgvBuilder.Run(run), inheritTerminal: true).ExitCode, cancellationToken);

    public Task<int> ExecAsync(OpenCodeRun run, IReadOnlyList<string> command, CancellationToken cancellationToken) =>
        Task.Run(() => ProcessRunner.Run(DockerArgvBuilder.Exec(run, command), inheritTerminal: true).ExitCode, cancellationToken);

    public Task<Result<bool>> RemoveContainerAsync(OpenCodeRun run, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var result = ProcessRunner.Run(["docker", "rm", "--force", run.ContainerName]);
            return result.ExitCode == 0
                ? Result<bool>.Ok(true)
                : Result<bool>.Fail(Failure.Generic($"could not remove container '{run.ContainerName}': {result.StdErr.Trim()}"));
        }, cancellationToken);

    public Task<Result<bool>> RemoveVolumeAsync(OpenCodeRun run, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            var result = ProcessRunner.Run(["docker", "volume", "rm", run.VolumeName]);
            return result.ExitCode == 0
                ? Result<bool>.Ok(true)
                : Result<bool>.Fail(Failure.Generic($"could not remove volume '{run.VolumeName}': {result.StdErr.Trim()}"));
        }, cancellationToken);

    private static bool DockerAvailable()
    {
        try
        {
            return ProcessRunner.Run(["docker", "version", "--format", "{{.Server.Version}}"]).ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
