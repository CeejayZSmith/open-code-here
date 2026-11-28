using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Application.Templates;

namespace Och.Cli.DryRun;

/// <summary>
/// Abstraction-only stand-in used by <c>--dry-run</c> when real Docker infra is not wired
/// (and by Phase 2 tests). Records the intent so the CLI can print resolved docker argv.
/// </summary>
public sealed class DryRunContainerRuntime : IContainerRuntime
{
    public ContainerRunSpec? LastRun { get; private set; }
    public List<ContainerRunSpec> OneShots { get; } = new();
    public List<(string Name, IReadOnlyDictionary<string, string> Labels)> Volumes { get; } = new();

    public Task<Result<int>> RunAsync(ContainerRunSpec spec, CancellationToken ct = default)
    {
        LastRun = spec;
        return Task.FromResult(Result<int>.Ok(0));
    }

    public Task<Result<int>> RunOneShotAsync(ContainerRunSpec spec, CancellationToken ct = default)
    {
        OneShots.Add(spec);
        return Task.FromResult(Result<int>.Ok(0));
    }

    public Task<Result<string>> CaptureAsync(ContainerRunSpec spec, CancellationToken ct = default) =>
        Task.FromResult(Result<string>.Ok(string.Empty));

    public Task<Result<Unit>> EnsureVolumeAsync(string name, IReadOnlyDictionary<string, string> labels, CancellationToken ct = default)
    {
        Volumes.Add((name, labels));
        return Task.FromResult(Result<Unit>.Ok(default));
    }

    public Task<Result<bool>> VolumeExistsAsync(string name, CancellationToken ct = default) =>
        Task.FromResult(Result<bool>.Ok(false));

    public Task<Result<Unit>> CopyVolumeAsync(string source, string destination, CancellationToken ct = default) =>
        Task.FromResult(Result<Unit>.Ok(default));

    public Task<Result<IReadOnlyList<string>>> RemoveManagedAsync(
        IReadOnlyDictionary<string, string> labels, ManagedResource kinds, CancellationToken ct = default) =>
        Task.FromResult(Result<IReadOnlyList<string>>.Ok([]));

    public Task<Result<bool>> IsAvailableAsync(CancellationToken ct = default) =>
        Task.FromResult(Result<bool>.Ok(true));
}

/// <summary>Dry-run image registry: resolves the tag without Docker.</summary>
public sealed class DryRunImageRegistry : IImageRegistry
{
    private readonly IFileSystem? _fs;

    public DryRunImageRegistry(IFileSystem? fs = null) => _fs = fs;

    public Task<Result<string>> EnsureImageAsync(Template templateSpec, bool allowPull, CancellationToken ct = default)
    {
        var pinned = templateSpec.Image.PinEnv is { } env
            ? Environment.GetEnvironmentVariable(env)
            : null;
        if (!string.IsNullOrWhiteSpace(pinned))
        {
            return Task.FromResult(Result<string>.Ok(pinned!));
        }

        // With a Dockerfile (build-on-demand) the image is built and tagged by och;
        // otherwise the base image is used as-is (pulled).
        if (_fs is not null && templateSpec.Image.BuildOnDemand && templateSpec.FolderPath is { } folder)
        {
            var dockerfile = Path.Combine(folder, templateSpec.Image.Dockerfile);
            if (_fs.FileExists(dockerfile))
            {
                return Task.FromResult(Result<string>.Ok(
                    ProjectIdentity.RecipeTag(templateSpec, dockerfile, _fs.ReadAllText(dockerfile))));
            }
        }

        var image = !string.IsNullOrWhiteSpace(templateSpec.Image.Base)
            ? templateSpec.Image.Base!
            : ProjectIdentity.ImageTag(templateSpec);
        return Task.FromResult(Result<string>.Ok(image));
    }

    public Task<Result<Unit>> PullAsync(string image, CancellationToken ct = default) =>
        Task.FromResult(Result<Unit>.Ok(default));

    public Task<Result<Unit>> BuildAsync(ImageBuildSpec spec, CancellationToken ct = default) =>
        Task.FromResult(Result<Unit>.Ok(default));
}
