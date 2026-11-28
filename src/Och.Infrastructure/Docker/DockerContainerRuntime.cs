using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;

namespace Och.Infrastructure.Docker;

/// <summary>
/// Builds and executes <c>docker</c> CLI invocations. All argv construction lives here.
/// </summary>
public sealed class DockerContainerRuntime : IContainerRuntime
{
    private readonly IProcessRunner _runner;

    public DockerContainerRuntime(IProcessRunner runner) => _runner = runner;

    private static bool Debug => Environment.GetEnvironmentVariable("OCH_DEBUG") == "1";

    public Task<Result<int>> RunAsync(ContainerRunSpec spec, CancellationToken ct = default) =>
        RunInternalAsync(spec, interactive: spec.Interactive, ct);

    public Task<Result<int>> RunOneShotAsync(ContainerRunSpec spec, CancellationToken ct = default) =>
        RunInternalAsync(spec with { Interactive = false }, interactive: false, ct);

    public async Task<Result<string>> CaptureAsync(ContainerRunSpec spec, CancellationToken ct = default)
    {
        var args = BuildRunArgs(spec, interactive: false);
        var result = await _runner.RunAsync(new ProcessSpec("docker", args), ct);
        if (result.IsFailure)
        {
            return Result<string>.Fail(result.Error!, result.FailureKind);
        }

        return result.Value.Succeeded
            ? Result<string>.Ok(result.Value.StdOut.Trim())
            : Result<string>.Fail($"docker run failed (exit {result.Value.ExitCode}): {result.Value.StdErr.Trim()}");
    }

    private async Task<Result<int>> RunInternalAsync(ContainerRunSpec spec, bool interactive, CancellationToken ct)
    {
        var args = BuildRunArgs(spec, interactive);
        if (Debug)
        {
            Console.Error.WriteLine("[debug] docker " + string.Join(' ', args));
        }

        var result = await _runner.RunAsync(
            new ProcessSpec("docker", args) { Interactive = interactive }, ct);
        if (result.IsFailure)
        {
            return Result<int>.Fail(result.Error!, result.FailureKind);
        }

        return Result<int>.Ok(result.Value.ExitCode);
    }

    public async Task<Result<Unit>> EnsureVolumeAsync(
        string name,
        IReadOnlyDictionary<string, string> labels,
        CancellationToken ct = default)
    {
        var exists = await _runner.RunAsync(new ProcessSpec("docker", ["volume", "inspect", name]), ct);
        if (exists.IsSuccess && exists.Value.Succeeded)
        {
            return Result<Unit>.Ok(default);
        }

        var args = new List<string> { "volume", "create" };
        foreach (var (k, v) in labels)
        {
            args.Add("--label");
            args.Add($"{k}={v}");
        }

        args.Add(name);

        var created = await _runner.RunAsync(new ProcessSpec("docker", args), ct);
        if (created.IsFailure)
        {
            return Result<Unit>.Fail(created.Error!);
        }

        return created.Value.Succeeded
            ? Result<Unit>.Ok(default)
            : Result<Unit>.Fail($"docker volume create failed: {created.Value.StdErr.Trim()}");
    }

    public async Task<Result<bool>> VolumeExistsAsync(string name, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync(new ProcessSpec("docker", ["volume", "inspect", name]), ct);
        return result.IsSuccess
            ? Result<bool>.Ok(result.Value.Succeeded)
            : Result<bool>.Fail(result.Error!, result.FailureKind);
    }

    public async Task<Result<Unit>> CopyVolumeAsync(string source, string destination, CancellationToken ct = default)
    {
        // A throwaway root container with both volumes mounted: copy contents (and dotfiles)
        // of the old volume into the new one. cp -a preserves ownership/modes.
        var spec = new ContainerRunSpec
        {
            Image = "alpine:3.20",
            Uid = 0,
            Gid = 0,
            Interactive = false,
            AutoRemove = true,
            Mounts =
            [
                new ContainerMount { VolumeName = source, Target = "/from" },
                new ContainerMount { VolumeName = destination, Target = "/to" },
            ],
            Command = ["sh", "-c", "cp -a /from/. /to/ || { status=$?; [ $status -eq 1 ] && [ -z \"$(ls -A /from)\" ] && exit 0; exit $status; }"],
        };

        var result = await RunOneShotAsync(spec, ct);
        if (result.IsFailure)
        {
            return Result<Unit>.Fail(result.Error!, result.FailureKind);
        }

        return result.Value == 0
            ? Result<Unit>.Ok(default)
            : Result<Unit>.Fail($"docker volume copy {source} -> {destination} failed (exit {result.Value})");
    }

    public async Task<Result<IReadOnlyList<string>>> RemoveManagedAsync(
        IReadOnlyDictionary<string, string> labels,
        ManagedResource kinds,
        CancellationToken ct = default)
    {
        var removed = new List<string>();

        if (kinds.HasFlag(ManagedResource.Containers))
        {
            var ids = await ListIdsAsync("ps", labels, ["-a"], ct);
            if (ids.Count > 0)
            {
                var rm = await _runner.RunAsync(new ProcessSpec("docker", ["rm", "-f", .. ids]), ct);
                if (rm.IsSuccess && rm.Value.Succeeded)
                {
                    removed.AddRange(ids);
                }
            }
        }

        if (kinds.HasFlag(ManagedResource.Volumes))
        {
            var vols = await ListIdsAsync("volume", labels, [], ct);
            if (vols.Count > 0)
            {
                var rm = await _runner.RunAsync(new ProcessSpec("docker", ["volume", "rm", .. vols]), ct);
                if (rm.IsSuccess && rm.Value.Succeeded)
                {
                    removed.AddRange(vols);
                }
            }
        }

        if (kinds.HasFlag(ManagedResource.Images))
        {
            var images = await ListIdsAsync("image", labels, [], ct);
            if (images.Count > 0)
            {
                var rm = await _runner.RunAsync(new ProcessSpec("docker", ["image", "rm", .. images]), ct);
                if (rm.IsSuccess && rm.Value.Succeeded)
                {
                    removed.AddRange(images);
                }
            }
        }

        return Result<IReadOnlyList<string>>.Ok(removed);
    }

    public async Task<Result<bool>> IsAvailableAsync(CancellationToken ct = default)
    {
        var result = await _runner.RunAsync(new ProcessSpec("docker", ["version", "--format", "{{.Server.Version}}"]), ct);
        if (result.IsFailure)
        {
            return result.FailureKind == FailureKind.MissingDependency
                ? Result<bool>.Ok(false)
                : Result<bool>.Fail(result.Error!);
        }

        return Result<bool>.Ok(result.Value.Succeeded);
    }

    private async Task<List<string>> ListIdsAsync(
        string kind,
        IReadOnlyDictionary<string, string> labels,
        IReadOnlyList<string> extra,
        CancellationToken ct)
    {
        var args = new List<string> { kind, "ls", "-q" };
        args.AddRange(extra);
        foreach (var (k, v) in labels)
        {
            args.Add("--filter");
            args.Add($"label={k}={v}");
        }

        var result = await _runner.RunAsync(new ProcessSpec("docker", args), ct);
        if (result.IsFailure || !result.Value.Succeeded)
        {
            return [];
        }

        return result.Value.StdOut
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
    }

    /// <summary>Translate a <see cref="ContainerRunSpec"/> to <c>docker run</c> argv.</summary>
    public static List<string> BuildRunArgs(ContainerRunSpec spec, bool interactive)
    {
        var args = new List<string> { "run" };
        if (spec.AutoRemove)
        {
            args.Add("--rm");
        }

        if (interactive)
        {
            args.Add("-it");
        }

        args.Add("--user");
        args.Add($"{spec.Uid}:{spec.Gid}");
        args.Add("-e");
        args.Add($"HOME={spec.Home}");
        args.Add("-w");
        args.Add(spec.WorkingDirectory);

        if (spec.ShmSize is { } shm)
        {
            args.Add("--shm-size");
            args.Add(shm);
        }

        if (spec.Name is not null)
        {
            args.Add("--name");
            args.Add(spec.Name);
        }

        foreach (var (k, v) in spec.Labels)
        {
            args.Add("--label");
            args.Add($"{k}={v}");
        }

        if (spec.EnvFile is not null)
        {
            args.Add("--env-file");
            args.Add(spec.EnvFile);
        }

        if (spec.Environment is not null)
        {
            foreach (var (k, v) in spec.Environment)
            {
                args.Add("-e");
                args.Add($"{k}={v}");
            }
        }

        foreach (var m in spec.Mounts)
        {
            var source = m.Source ?? m.VolumeName
                ?? throw new InvalidOperationException("mount has neither source nor volume");
            args.Add("-v");
            args.Add($"{source}:{m.Target}{(m.Readonly ? ":ro" : string.Empty)}");
        }

        args.Add(spec.Image);
        args.AddRange(spec.Command);
        return args;
    }
}
