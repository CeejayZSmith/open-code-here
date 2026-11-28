using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Application.Services;

namespace Och.Application.Templates;

/// <summary>
/// <c>och doctor [DIR]</c>: read-only checks that a run really is self-contained - only the
/// project (or a layout's listed paths) is visible from the host, and every other project
/// path is a named volume - plus a Docker daemon check. Changes nothing.
/// </summary>
public sealed class Doctor
{
    private const string Workspace = "/workspace/main";
    private const string FakeImage = "och-doctor:noop";

    private readonly RunProject _runProject;
    private readonly IContainerRuntime _runtime;
    private readonly IFileSystem _fs;

    public Doctor(RunProject runProject, IContainerRuntime runtime, IFileSystem fs)
    {
        _runProject = runProject;
        _runtime = runtime;
        _fs = fs;
    }

    public async Task<Result<DoctorReport>> ExecuteAsync(
        Template template,
        RunOptions options,
        CancellationToken ct = default)
    {
        var projectDir = Path.GetFullPath(options.ProjectDir);
        var checks = new List<DoctorCheck>();

        var docker = await _runtime.IsAvailableAsync(ct);
        checks.Add(docker.IsSuccess && docker.Value
            ? new DoctorCheck("docker", true, "daemon reachable")
            : new DoctorCheck("docker", false, "daemon not reachable (is Docker running?)"));

        // Assembling is pure: no image, volume or container is touched.
        var spec = _runProject.Assemble(template, null, options with { DryRun = true }, FakeImage);
        if (spec is not null && !spec.IsSuccess)
        {
            checks.Add(new DoctorCheck("mounts", false, spec.Error!));
            return Result<DoctorReport>.Ok(new DoctorReport(spec.FailureKind, checks, Spec: null, ProjectDir: projectDir));
        }

        if (spec is null)
        {
            return Result<DoctorReport>.Ok(new DoctorReport(FailureKind.None, checks, Spec: null, ProjectDir: projectDir));
        }

        var run = spec.Value;

        // 1. Host exposure: only paths inside the project are bind-mounted from the host.
        //    Extras from -d are not part of this report (add them only when the user asks).
        var hostSources = run.Mounts
            .Where(m => m.Source is not null && !_runProject.IsOchConfigMount(m))
            .Select(m => Path.GetFullPath(m.Source!))
            .Where(s => !IsInside(s, Path.Combine(_fs.DataDirectory, "och")))
            .ToList();
        var outside = hostSources.Where(s => !IsInside(s, projectDir)).ToList();
        checks.Add(outside.Count == 0
            ? new DoctorCheck("host paths", true,
                template.Project is null
                    ? $"only {projectDir} is mounted from the host"
                    : $"{hostSources.Count} project path(s) mounted from the host (layout template)")
            : new DoctorCheck("host paths", false, "mounted from outside the project: " + string.Join(", ", outside)));

        // 2. Containment: inside the project, every mount is either a shared project path or
        //    och's own empty scratch dir (container-only) - never elsewhere on the host.
        var leaks = run.Mounts
            .Where(m => IsInside(m.Target, Workspace, allowRoot: false))
            .Where(m => m.Source is null
                ? m.VolumeName is null
                : !IsInside(Path.GetFullPath(m.Source), projectDir)
                  && !IsInside(Path.GetFullPath(m.Source), Path.Combine(_fs.DataDirectory, "och")))
            .Select(m => m.Target)
            .ToList();
        checks.Add(leaks.Count == 0
            ? new DoctorCheck("containment", true,
                template.Project is null
                    ? "the whole project is shared and nothing else"
                    : "only the shared project paths come from the host; the rest is container-only")
            : new DoctorCheck("containment", false, "not shared or container-only: " + string.Join(", ", leaks)));

        // 4. Persistence: named volumes must be scoped to this project's hash.
        var volumes = run.Mounts
            .Where(m => m.VolumeName is not null)
            .Select(m => m.VolumeName!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var prefix = $"och-{ProjectIdentity.Hash(projectDir)}-";
        var misScoped = volumes.Where(v => !v.StartsWith(prefix, StringComparison.Ordinal)).ToList();
        checks.Add(volumes.Count == 0
            ? new DoctorCheck("persistence", false, "no named volumes: state would be lost when och exits")
            : misScoped.Count == 0
                ? new DoctorCheck("persistence", true, $"{volumes.Count} project-scoped volume(s) survive a restart")
                : new DoctorCheck("persistence", false, "volume(s) not scoped to this project: " + string.Join(", ", misScoped)));

        // 5. Secrets: anything the agent can read under the shared paths.
        var secrets = run.Mounts
            .Where(m => m.Source is not null && !_runProject.IsOchConfigMount(m) && _fs.DirectoryExists(m.Source!))
            .SelectMany(m => SecretFiles.Find(_fs.EnumerateFiles(m.Source!)))
            .ToList();
        checks.Add(secrets.Count == 0
            ? new DoctorCheck("secrets", true, "no .env / *.pem / *.key files in shared paths")
            : new DoctorCheck("secrets", true,
                "the agent can read: " + string.Join(", ", secrets) + " (move them out or accept the risk)"));

        return Result<DoctorReport>.Ok(new DoctorReport(FailureKind.None, checks, run, projectDir));
    }

    private static bool IsInside(string path, string directory, bool allowRoot = true)
    {
        var normalized = directory.TrimEnd('/');
        return (allowRoot && path == normalized) || path.StartsWith(normalized + "/", StringComparison.Ordinal);
    }
}

public sealed record DoctorCheck(string Name, bool Ok, string Detail);

public sealed record DoctorReport(FailureKind FailureKind, IReadOnlyList<DoctorCheck> Checks, ContainerRunSpec? Spec, string ProjectDir)
{
    public bool Ok => Spec is not null && Checks.All(c => c.Ok);
}
