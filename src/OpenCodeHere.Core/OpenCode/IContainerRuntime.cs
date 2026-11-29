using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Core.OpenCode;

/// <summary>The container runtime <c>och</c> drives.</summary>
public interface IContainerRuntime
{
    /// <summary>The argv that would run opencode, for <c>--dry-run</c>.</summary>
    IReadOnlyList<string> Describe(OpenCodeRun run);

    /// <summary>Hands a freshly created volume to the run user (idempotent).</summary>
    Task<Result<bool>> EnsureVolumeOwnedAsync(OpenCodeRun run, CancellationToken cancellationToken);

    /// <summary>Runs opencode attached to the terminal and returns its exit code.</summary>
    Task<int> RunInteractiveAsync(OpenCodeRun run, CancellationToken cancellationToken);

    /// <summary>Runs a command inside the project's running container, attached to the terminal.</summary>
    Task<int> ExecAsync(OpenCodeRun run, IReadOnlyList<string> command, CancellationToken cancellationToken);

    /// <summary>Force-removes any container left with the run's name (normally a no-op).</summary>
    Task<Result<bool>> RemoveContainerAsync(OpenCodeRun run, CancellationToken cancellationToken);

    /// <summary>Removes the project's volume and everything in it.</summary>
    Task<Result<bool>> RemoveVolumeAsync(OpenCodeRun run, CancellationToken cancellationToken);
}
