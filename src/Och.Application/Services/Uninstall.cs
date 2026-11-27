using Och.Application.Abstractions;
using Och.Application.Results;

namespace Och.Application.Services;

/// <summary>
/// <c>och uninstall</c>. Default: nothing to remove from the config (the binary removal is
/// done by the shell installer / the CLI's own file). <c>--purge</c> deletes all config +
/// secrets; <c>--volumes</c> removes Docker resources by label. Double-run safe.
/// </summary>
public sealed class Uninstall
{
    private readonly IFileSystem _fs;
    private readonly IConfigStore _config;
    private readonly IContainerRuntime _runtime;

    public Uninstall(IFileSystem fs, IConfigStore config, IContainerRuntime runtime)
    {
        _fs = fs;
        _config = config;
        _runtime = runtime;
    }

    public async Task<Result<UninstallOutcome>> ExecuteAsync(
        bool purge,
        bool volumes,
        CancellationToken ct = default)
    {
        var removed = new List<string>();

        if (purge && _fs.DirectoryExists(_fs.ConfigDirectory))
        {
            _fs.Delete(_fs.ConfigDirectory);
            removed.Add(_fs.ConfigDirectory);
        }

        if (volumes)
        {
            var labels = new Dictionary<string, string> { [RunProject.ManagedLabel] = "true" };
            var result = await _runtime.RemoveManagedAsync(labels, ManagedResource.All, ct);
            if (result.IsFailure)
            {
                return Result<UninstallOutcome>.Fail(result.Error!);
            }

            removed.AddRange(result.Value);
        }

        return Result<UninstallOutcome>.Ok(new UninstallOutcome(removed));
    }
}

public sealed record UninstallOutcome(IReadOnlyList<string> Removed);
