namespace Och.Application.Models;

/// <summary>
/// Per-project state persisted in <c>&lt;project&gt;/.och/state.json</c>. Version 1 layout.
/// </summary>
public sealed record ProjectState
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;

    /// <summary>Template name in effect (e.g. "full", "unity").</summary>
    public required string Template { get; init; }

    /// <summary>Absolute, resolved project directory.</summary>
    public required string ProjectDir { get; init; }

    public IReadOnlyList<ExternalMount> Externals { get; init; } = [];

    /// <summary>Deterministic container name derived from the project path hash.</summary>
    public required string ContainerName { get; init; }

    /// <summary>opencode session id to resume on the next run; null when none recorded.</summary>
    public string? LastSession { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>A read-only extra directory from <c>-d</c> flags, persisted in state.</summary>
public sealed record ExternalMount
{
    public required string Source { get; init; }

    public required string Target { get; init; }

    public bool Readonly { get; init; } = true;
}
