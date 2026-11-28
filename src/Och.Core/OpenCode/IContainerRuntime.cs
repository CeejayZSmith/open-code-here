using Och.Core.Results;

namespace Och.Core.OpenCode;

/// <summary>The container runtime <c>och</c> drives.</summary>
public interface IContainerRuntime
{
    /// <summary>The argv that would run the session, for <c>--dry-run</c>.</summary>
    IReadOnlyList<string> Describe(OpenCodeRun run);

    /// <summary>Hands a freshly created volume to the run user (idempotent).</summary>
    Task<Result<bool>> EnsureVolumeOwnedAsync(OpenCodeRun run, CancellationToken cancellationToken);

    /// <summary>Runs opencode attached to the terminal and returns its exit code.</summary>
    Task<int> RunInteractiveAsync(OpenCodeRun run, CancellationToken cancellationToken);

    /// <summary>Returns the most recent session id, or <c>null</c> if it cannot be read.</summary>
    Task<string?> CaptureLatestSessionAsync(OpenCodeRun run, CancellationToken cancellationToken);
}
