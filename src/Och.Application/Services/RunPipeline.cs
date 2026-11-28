using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Application.Templates;

namespace Och.Application.Services;

/// <summary>
/// Ordered, idempotent run pipeline (PLAN §6, §8):
/// resolve image -> ensure volumes -> ensure volume ownership -> setup hooks ->
/// license -> run container. Each step reports success/skip/failure; the first failure
/// stops the pipeline.
/// </summary>
public sealed class RunPipeline
{
    private readonly IContainerRuntime _runtime;
    private readonly IImageRegistry _images;
    private readonly IFileSystem _fs;
    private readonly RunProject _runProject;

    public RunPipeline(
        IContainerRuntime runtime,
        IImageRegistry images,
        IFileSystem fs,
        RunProject runProject)
    {
        _runtime = runtime;
        _images = images;
        _fs = fs;
        _runProject = runProject;
    }

    public async Task<RunOutcome> ExecuteAsync(
        Template template,
        ProjectState? state,
        RunOptions options,
        bool allowPull,
        Action<string>? onProgress = null,
        CancellationToken ct = default)
    {
        var outcome = new RunOutcome();
        var templateName = template.Name ?? options.TemplateName;

        // 1. docker availability
        onProgress?.Invoke("checking docker");
        var avail = await _runtime.IsAvailableAsync(ct);
        if (avail.IsFailure)
        {
            return outcome.Add("docker", StepOutcome.Failed(avail.Error!, FailureKind.MissingDependency));
        }

        if (!avail.Value)
        {
            return outcome.Add("docker",
                StepOutcome.Failed("docker daemon not reachable.", FailureKind.MissingDependency));
        }

        outcome.Add("docker", StepOutcome.Done());

        // 2. image
        onProgress?.Invoke($"preparing image {template.Image.Base ?? templateName}");
        var image = await _images.EnsureImageAsync(template, allowPull, ct);
        if (image.IsFailure)
        {
            return outcome.Add("image", StepOutcome.Failed(image.Error!, image.FailureKind));
        }

        outcome.Add("image", StepOutcome.Done(image.Value));

        // 3. volumes (template volumes + any volumes declared inside the project layout)
        var labels = ManagedLabels(options.ProjectDir);
        var volumeNames = AllVolumeNames(template, options.ProjectDir);
        foreach (var (name, _) in volumeNames)
        {
            var volResult = await _runtime.EnsureVolumeAsync(name, labels, ct);
            if (volResult.IsFailure)
            {
                return outcome.Add($"volume {name}", StepOutcome.Failed(volResult.Error!));
            }

            // Upgrading from the pre-project-scoped naming: keep the data the user already has.
            var exists = await _runtime.VolumeExistsAsync(name, ct);
            if (exists.IsSuccess && !exists.Value)
            {
                var legacy = ProjectIdentity.LegacyVolumeName(templateName, LegacyVolumeSuffix(options.ProjectDir, name));
                var legacyExists = await _runtime.VolumeExistsAsync(legacy, ct);
                if (legacyExists.IsSuccess && legacyExists.Value)
                {
                    onProgress?.Invoke($"adopting existing volume {legacy}");
                    await _runtime.CopyVolumeAsync(legacy, name, ct);
                }
            }
        }

        // 3b. fix volume ownership once (Docker copies image content into new volumes as
        // root, leaving dirs the run uid can't write). Gated by a sentinel per volume.
        if (volumeNames.Count > 0 && !options.DryRun)
        {
            onProgress?.Invoke("fixing volume ownership");
            // Build a throwaway spec with the image so the one-shots can run.
            var probeSpec = _runProject.Assemble(template, state, options, image.Value);
            if (probeSpec.IsSuccess)
            {
                await FixVolumeOwnershipAsync(volumeNames, probeSpec.Value, options, ct);
            }
        }

        outcome.Add("volumes", StepOutcome.Done());

        // 4. assemble the base run spec (reused by one-shot steps and the final run).
        var specResult = _runProject.Assemble(template, state, options, image.Value);
        if (specResult.IsFailure)
        {
            return outcome.Add("spec", StepOutcome.Failed(specResult.Error!, specResult.FailureKind));
        }

        var baseSpec = specResult.Value;
        outcome.RunSpec = baseSpec;

        // 4b. create any missing host mount *directories* the template asked to create
        // (Assets, etc.), so Docker doesn't create them root-owned. File targets (e.g.
        // ProjectVersion.txt) are optional and simply aren't mounted when absent.
        foreach (var mount in baseSpec.Mounts)
        {
            if (mount.Create && mount.Source is { } src && !_fs.FileExists(src) && !_fs.DirectoryExists(src))
            {
                _fs.EnsureDirectory(src);
            }
        }

        // 4c. och-owned scratch dirs (container-only project paths) must be writable by the
        // run UID; they are created read-only-created by the host, so chown them once.
        foreach (var mount in baseSpec.Mounts)
        {
            if (mount.Chown && mount.Source is { } src)
            {
                await _runtime.RunOneShotAsync(RootChownSpec(baseSpec, src, mount.Target, options), ct);
            }
        }

        // 3c. keep container-only output out of version control (layout templates only).
        if (template.Project is { ManageGitIgnore: true } layout)
        {
            var ignore = layout.Private
                .Select(v => "/" + ProjectDirectory.Normalize(v))
                .Concat(SecretFiles.IgnoreGlobs.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            var added = GitIgnore.EnsureEntries(_fs, options.ProjectDir, ignore);
            if (added > 0)
            {
                onProgress?.Invoke($"added {added} entr{(added == 1 ? "y" : "ies")} to .gitignore");
            }
        }

        // 4. assembled the base run spec below.

        // 4a. report secret-looking files in trees the agent can read (never blocks the run).
        var secretWarnings = SecretWarnings(baseSpec, template);
        foreach (var warning in secretWarnings)
        {
            onProgress?.Invoke($"warning: {warning}");
        }

        // 5. setup hooks
        var setup = await RunSetupStepsAsync(template, baseSpec, onProgress, ct);
        outcome.Add("setup", setup);
        if (setup is StepOutcome.Failure)
        {
            return outcome;
        }

        // 6. license (warnings only; never fatal per PLAN §12)
        if (template.License is { } license)
        {
            onProgress?.Invoke("checking license");
            var lic = await RunLicenseAsync(license, baseSpec, ct);
            outcome.Add("license", lic);
        }

        // 7. dry-run stops here
        if (options.DryRun)
        {
            outcome.Add("run", StepOutcome.Skipped("dry-run"));
            return outcome;
        }

        // 8. run
        onProgress?.Invoke("starting opencode");
        var run = await _runtime.RunAsync(baseSpec, ct);
        if (run.IsFailure)
        {
            return outcome.Add("run", StepOutcome.Failed(run.Error!, run.FailureKind));
        }

        var succeeded = run.Value == 0;
        outcome.Add("run",
            succeeded
                ? StepOutcome.Done()
                : StepOutcome.Failed($"opencode exited with code {run.Value}"));

        // 9. a clean exit leaves no files on the host: drop container-only directories that
        // were never written to (a tool that did use them keeps them for the next run).
        if (succeeded && template.Project is not null)
        {
            foreach (var mount in baseSpec.Mounts.Where(m => m.Create && m.Source is not null))
            {
                if (_fs.DirectoryExists(mount.Source!)
                    && !_fs.EnumerateFiles(mount.Source!).Any()
                    && !_fs.EnumerateDirectories(mount.Source!).Any())
                {
                    _fs.Delete(mount.Source!);
                }
            }
        }

        return outcome;
    }

    private async Task FixVolumeOwnershipAsync(
        IReadOnlyList<(string VolumeName, string Target)> volumes,
        ContainerRunSpec probeSpec,
        RunOptions options,
        CancellationToken ct)
    {
        foreach (var (name, target) in volumes)
        {
            var mount = new ContainerMount { VolumeName = name, Target = target };

            // Root one-shot: fix ownership of the volume. Run every time (cheap; chown of an
            // already-correct tree is fast) so a dir created root-owned by a prior run or by
            // Docker's initial volume copy can't leave the run uid unable to write.
            var spec = probeSpec with
            {
                Uid = 0,
                Gid = 0,
                Interactive = false,
                Name = null,
                Mounts = [mount],
                EnvFile = null,
                Environment = null,
                Command =
                [
                    "sh", "-c",
                    $"chown -R {options.Uid}:{options.Gid} {target} && touch {target}/.och-owner-ok",
                ],
            };

            await _runtime.RunOneShotAsync(spec, ct);
        }
    }

    /// <summary>Every named volume a run needs.</summary>
    private static List<(string VolumeName, string Target)> AllVolumeNames(Template template, string projectDir)
    {
        var result = new List<(string, string)>();
        foreach (var volume in template.Volumes ?? [])
        {
            result.Add((ProjectIdentity.VolumeName(projectDir, volume.Name), volume.Target));
        }

        if (template.Project is not null)
        {
            result.Add((ProjectIdentity.VolumeName(projectDir, "main"), "/workspace/main"));
        }

        return result;
    }

    /// <summary>Volume name without the project prefix, for legacy-volume adoption.</summary>
    private static string LegacyVolumeSuffix(string projectDir, string scopedName) =>
        scopedName[$"och-{ProjectIdentity.Hash(projectDir)}-".Length..];

    /// <summary>
    /// Secret-looking files (`.env`, `*.pem`, `*.key`, ...) in the trees the agent can read.
    /// Reported as warnings: the run still happens (use `.dockerignore`-style excludes or
    /// move the secret out of the project to silence them).
    /// </summary>
    private List<string> SecretWarnings(ContainerRunSpec spec, Template template)
    {
        var warnings = new List<string>();
        foreach (var mount in spec.Mounts)
        {
            if (mount.Source is not { } source || _runProject.IsOchConfigMount(mount) || !_fs.DirectoryExists(source))
            {
                continue;
            }

            // A layout template only shares declared paths; scan the whole shared tree.
            var hits = SecretFiles.Find(
                _fs.EnumerateFiles(source).Select(f => Path.GetFileName(f)));
            if (hits.Count > 0)
            {
                warnings.Add($"{source} contains {string.Join(", ", hits)} - the agent can read these");
            }
        }

        return warnings;
    }


    /// <summary>Root one-shot that chowns an och-owned scratch directory to the run UID.</summary>
    private static ContainerRunSpec RootChownSpec(ContainerRunSpec spec, string hostSource, string target, RunOptions options) =>
        spec with
        {
            Uid = 0,
            Gid = 0,
            Interactive = false,
            Name = null,
            Mounts = [new ContainerMount { Source = hostSource, Target = target }],
            EnvFile = null,
            Environment = null,
            Command = ["sh", "-c", $"chown -R {options.Uid}:{options.Gid} {target}"],
        };

    private async Task<StepOutcome> RunSetupStepsAsync(
        Template template,
        ContainerRunSpec baseSpec,
        Action<string>? onProgress,
        CancellationToken ct)
    {
        if (template.Setup is not { Count: > 0 })
        {
            return StepOutcome.Skipped("none");
        }

        var ran = 0;
        var skipped = 0;
        var total = template.Setup.Count;
        var index = 0;

        foreach (var step in template.Setup)
        {
            index++;
            // Idempotent gating: if the "already present" check succeeds, skip the step.
            if (step.IfMissing is { Length: > 0 } check)
            {
                onProgress?.Invoke($"setup {index}/{total}: checking");
                var probe = await _runtime.RunOneShotAsync(
                    WithCommand(baseSpec, ["sh", "-c", check], null), ct);
                if (probe.IsSuccess && probe.Value == 0)
                {
                    skipped++;
                    continue;
                }
            }

            onProgress?.Invoke($"setup {index}/{total}: running (this may take a while)");
            var spec = WithCommand(baseSpec, ["sh", "-c", step.Run], step.Env);
            var result = await _runtime.RunOneShotAsync(spec, ct);
            if (result.IsFailure)
            {
                return StepOutcome.Failed(result.Error!);
            }

            if (result.Value != 0)
            {
                return StepOutcome.Failed($"setup step failed (exit {result.Value}): {step.Run}");
            }

            ran++;
        }

        return StepOutcome.Done(skipped == 0 ? $"{ran} step(s)" : $"{ran} run, {skipped} already present");
    }

    private async Task<StepOutcome> RunLicenseAsync(LicenseSpec license, ContainerRunSpec baseSpec, CancellationToken ct)
    {
        var check = await _runtime.RunOneShotAsync(
            WithCommand(baseSpec, ["sh", "-c", license.Check], null), ct);

        if (check.IsSuccess && check.Value == 0)
        {
            return StepOutcome.Skipped("already licensed");
        }

        var activate = await _runtime.RunOneShotAsync(
            WithCommand(baseSpec, ["sh", "-c", license.Activate], null), ct);

        return activate.IsSuccess && activate.Value == 0
            ? StepOutcome.Done("activated")
            : StepOutcome.Skipped("activation failed (warning, continuing)");
    }

    private static ContainerRunSpec WithCommand(
        ContainerRunSpec spec,
        IReadOnlyList<string> command,
        IReadOnlyDictionary<string, string>? extraEnv) =>
        spec with
        {
            Command = command,
            Interactive = false,
            AutoRemove = true,
            // One-shots must not reuse the interactive run's --name (Docker rejects dupes).
            Name = null,
            Environment = MergeEnv(spec.Environment, extraEnv),
        };

    private static IReadOnlyDictionary<string, string>? MergeEnv(
        IReadOnlyDictionary<string, string>? a,
        IReadOnlyDictionary<string, string>? b)
    {
        if (a is null || a.Count == 0)
        {
            return b is { Count: > 0 } ? b : null;
        }

        if (b is null || b.Count == 0)
        {
            return a;
        }

        var merged = new Dictionary<string, string>(a);
        foreach (var (k, v) in b)
        {
            merged[k] = v;
        }

        return merged;
    }

    private static Dictionary<string, string> ManagedLabels(string projectDir) =>
        new()
        {
            [RunProject.ManagedLabel] = "true",
            [RunProject.ProjectLabel] = ProjectIdentity.Hash(projectDir),
        };
}
