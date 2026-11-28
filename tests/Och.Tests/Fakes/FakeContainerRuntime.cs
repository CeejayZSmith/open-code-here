using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Tests.Fakes;

namespace Och.Tests.Fakes;

/// <summary>IContainerRuntime that records calls and lets tests script one-shot exit codes.</summary>
public sealed class FakeContainerRuntime : IContainerRuntime
{
    public List<ContainerRunSpec> OneShots { get; } = new();
    public ContainerRunSpec? FinalRun { get; private set; }
    public List<string> Volumes { get; } = new();

    /// <summary>Output returned by CaptureAsync (e.g. opencode session-list JSON).</summary>
    public string? CaptureOutput { get; set; }

    /// <summary>Called for each one-shot; return the exit code to script behavior.</summary>
    public Func<ContainerRunSpec, int> OneShotExit { get; set; } = _ => 0;

    public Task<Result<int>> RunAsync(ContainerRunSpec spec, CancellationToken ct = default)
    {
        FinalRun = spec;
        return Task.FromResult(Result<int>.Ok(0));
    }

    public Task<Result<int>> RunOneShotAsync(ContainerRunSpec spec, CancellationToken ct = default)
    {
        OneShots.Add(spec);
        return Task.FromResult(Result<int>.Ok(OneShotExit(spec)));
    }

    public Task<Result<string>> CaptureAsync(ContainerRunSpec spec, CancellationToken ct = default) =>
        Task.FromResult(Result<string>.Ok(CaptureOutput ?? string.Empty));

    public Task<Result<Unit>> EnsureVolumeAsync(string name, IReadOnlyDictionary<string, string> labels, CancellationToken ct = default)
    {
        Volumes.Add(name);
        return Task.FromResult(Result<Unit>.Ok(default));
    }

    /// <summary>Volumes that already exist; scripted by tests to exercise legacy adoption.</summary>
    public HashSet<string> ExistingVolumes { get; } = new(StringComparer.Ordinal);

    public List<(string From, string To)> VolumeCopies { get; } = new();

    public Task<Result<bool>> VolumeExistsAsync(string name, CancellationToken ct = default) =>
        Task.FromResult(Result<bool>.Ok(ExistingVolumes.Contains(name)));

    public Task<Result<Unit>> CopyVolumeAsync(string source, string destination, CancellationToken ct = default)
    {
        VolumeCopies.Add((source, destination));
        return Task.FromResult(Result<Unit>.Ok(default));
    }

    public Task<Result<IReadOnlyList<string>>> RemoveManagedAsync(IReadOnlyDictionary<string, string> labels, ManagedResource kinds, CancellationToken ct = default) =>
        Task.FromResult(Result<IReadOnlyList<string>>.Ok([]));

    public Task<Result<bool>> IsAvailableAsync(CancellationToken ct = default) =>
        Task.FromResult(Result<bool>.Ok(true));
}

/// <summary>IContainerRuntime that records the labels each removal used.</summary>
public sealed class RecordingContainerRuntime : IContainerRuntime
{
    public List<IReadOnlyDictionary<string, string>> RemoveLabels { get; } = new();

    public Task<Result<int>> RunAsync(ContainerRunSpec spec, CancellationToken ct = default) =>
        Task.FromResult(Result<int>.Ok(0));

    public Task<Result<int>> RunOneShotAsync(ContainerRunSpec spec, CancellationToken ct = default) =>
        Task.FromResult(Result<int>.Ok(0));

    public Task<Result<string>> CaptureAsync(ContainerRunSpec spec, CancellationToken ct = default) =>
        Task.FromResult(Result<string>.Ok(string.Empty));

    public Task<Result<Unit>> EnsureVolumeAsync(string name, IReadOnlyDictionary<string, string> labels, CancellationToken ct = default) =>
        Task.FromResult(Result<Unit>.Ok(default));

    public Task<Result<bool>> VolumeExistsAsync(string name, CancellationToken ct = default) =>
        Task.FromResult(Result<bool>.Ok(false));

    public Task<Result<Unit>> CopyVolumeAsync(string source, string destination, CancellationToken ct = default) =>
        Task.FromResult(Result<Unit>.Ok(default));

    public Task<Result<IReadOnlyList<string>>> RemoveManagedAsync(
        IReadOnlyDictionary<string, string> labels,
        ManagedResource kinds,
        CancellationToken ct = default)
    {
        RemoveLabels.Add(new Dictionary<string, string>(labels));
        return Task.FromResult(Result<IReadOnlyList<string>>.Ok([]));
    }

    public Task<Result<bool>> IsAvailableAsync(CancellationToken ct = default) =>
        Task.FromResult(Result<bool>.Ok(true));
}

/// <summary>IImageRegistry returning a fixed tag without I/O.</summary>
public sealed class FakeImageRegistry : IImageRegistry
{
    public Task<Result<string>> EnsureImageAsync(Template templateSpec, bool allowPull, CancellationToken ct = default) =>
        Task.FromResult(Result<string>.Ok(templateSpec.Image.Base ?? "img:latest"));

    public Task<Result<Unit>> PullAsync(string image, CancellationToken ct = default) =>
        Task.FromResult(Result<Unit>.Ok(default));

    public Task<Result<Unit>> BuildAsync(ImageBuildSpec spec, CancellationToken ct = default) =>
        Task.FromResult(Result<Unit>.Ok(default));
}
