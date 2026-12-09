using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.Projects;
using OpenCodeHere.Core.Results;
using OpenCodeHere.Core.Templates;

namespace OpenCodeHere.Core.OpenCode;

/// <summary>The <c>och</c> use cases: initialize, run, and rebuild a project's container.</summary>
public sealed class OpenCodeRunner(
    IProjectStore projects,
    IOpenCodeHereConfigStore config,
    IContainerRuntime runtime,
    ITemplateStore templates,
    ITemplateImageBuilder images,
    IUserConfirmation confirmation,
    IEnvironment environment,
    IFileSystem fileSystem,
    ICLIWriter output)
{
    /// <summary>
    /// Creates <c>.och/</c> for a project, optionally recording a template and adding
    /// read-only additional directories. Fails if the project is already initialized.
    /// </summary>
    public Result<int> Init(string? directory, string? template, IReadOnlyList<string>? additionalDirectories = null)
    {
        var projectDirectory = ResolveDirectory(directory);
        if (!fileSystem.DirectoryExists(projectDirectory))
        {
            return Failure.Usage($"project directory does not exist: {projectDirectory}");
        }

        if (projects.Exists(projectDirectory))
        {
            return Failure.Usage(
                $"'{projectDirectory}' is already an OpenCodeHere project"
                + $"{Environment.NewLine}hint: use 'och add-additional-directory' to add read-only directories.");
        }

        var additional = ResolveAdditionalDirectories(additionalDirectories);
        if (!additional.IsSuccess)
        {
            return additional.Failure!.Value;
        }

        var project = templates.FindProject(projectDirectory);
        if (!project.IsSuccess)
        {
            return project.Failure!.Value;
        }

        if (project.Value is not null && template is not null)
        {
            return Failure.Usage(
                $"'{projectDirectory}' defines its own template in och-template/; "
                + "initialize without --template, or remove och-template/ first");
        }

        if (template is not null && templates.Find(template) is null)
        {
            return UnknownTemplate(template);
        }

        WarnIfShadowed(template);

        var initialized = projects.Init(projectDirectory);
        if (!initialized.IsSuccess)
        {
            return initialized.Failure!.Value;
        }

        var created = initialized.Value!;
        if (template is not null)
        {
            if (!projects.SaveTemplate(created, template).IsSuccess)
            {
                return Failure.Generic($"could not save template for {projectDirectory}");
            }

            created = created with { Config = created.Config with { Template = template } };
        }

        if (additional.Value!.Count > 0)
        {
            if (!projects.SaveAdditionalDirectories(created, additional.Value!).IsSuccess)
            {
                return Failure.Generic($"could not save additional directories for {projectDirectory}");
            }

            created = created with { Config = created.Config with { AdditionalDirectories = additional.Value! } };
        }

        var message = $"Initialized empty OpenCodeHere project in {Path.Combine(projectDirectory, ".och")}"
            + (template is null ? string.Empty : $" (template: {template})")
            + (project.Value is null ? string.Empty : $" (using project template och-template/)");
        foreach (var added in created.Config.AdditionalDirectories)
        {
            message += $"{Environment.NewLine}  read-only {added} at {AdditionalTarget(added)}";
        }

        return Inform(message);
    }

    /// <summary>
    /// Adds a host directory to an initialized project as a read-only mount at
    /// <c>/additional/&lt;name&gt;</c>. A directory that is already mounted is a no-op.
    /// </summary>
    public Result<int> AddAdditionalDirectory(string? directory, string? additionalDirectory)
    {
        var projectDirectory = ResolveDirectory(directory);
        if (!fileSystem.DirectoryExists(projectDirectory))
        {
            return Failure.Usage($"project directory does not exist: {projectDirectory}");
        }

        if (additionalDirectory is null)
        {
            return Failure.Usage("no directory given; usage: och add-additional-directory <dir>");
        }

        var resolved = ResolveAdditionalDirectories([additionalDirectory]);
        if (!resolved.IsSuccess)
        {
            return resolved.Failure!.Value;
        }

        var opened = projects.Open(projectDirectory);
        if (!opened.IsSuccess)
        {
            return opened.Failure!.Value.Kind == FailureKind.NotInitialized
                ? new Failure(
                    FailureKind.NotInitialized,
                    $"{opened.Failure!.Value.Message}{Environment.NewLine}"
                    + $"hint: run 'och init {projectDirectory}' first.")
                : opened.Failure!.Value;
        }

        var project = opened.Value!;
        var added = resolved.Value![0];
        if (project.Config.AdditionalDirectories.Contains(added, StringComparer.Ordinal))
        {
            output.WriteError($"{added} is already mounted at {AdditionalTarget(added)}.");
            return Result<int>.Ok(0);
        }

        var merged = MergeAdditionalDirectories(project.Config.AdditionalDirectories, [added]);
        if (!projects.SaveAdditionalDirectories(project, merged).IsSuccess)
        {
            return Failure.Generic($"could not save additional directories for {projectDirectory}");
        }

        output.WriteLine($"Added read-only directory {added} at {AdditionalTarget(added)}");
        return Result<int>.Ok(0);
    }

    /// <summary>
    /// Resolves and validates <c>--additional-directory</c> values: each must be an existing,
    /// absolute directory (not a filesystem root), and duplicates are collapsed.
    /// </summary>
    private Result<IReadOnlyList<string>> ResolveAdditionalDirectories(IReadOnlyList<string>? directories)
    {
        if (directories is null || directories.Count == 0)
        {
            return Result<IReadOnlyList<string>>.Ok([]);
        }

        var resolved = new List<string>();
        foreach (var raw in directories)
        {
            var path = ResolveDirectory(raw);
            if (!fileSystem.DirectoryExists(path))
            {
                return Failure.Usage($"additional directory does not exist: {path}");
            }

            if (AdditionalTargetName(path) is null)
            {
                return Failure.Usage($"cannot use a filesystem root as an additional directory: {path}");
            }

            if (!resolved.Contains(path, StringComparer.Ordinal))
            {
                resolved.Add(path);
            }
        }

        return Result<IReadOnlyList<string>>.Ok(resolved);
    }

    private static List<string> MergeAdditionalDirectories(
        IReadOnlyList<string> existing,
        IReadOnlyList<string> added)
    {
        var merged = new List<string>(existing);
        foreach (var path in added)
        {
            if (!merged.Contains(path, StringComparer.Ordinal))
            {
                merged.Add(path);
            }
        }

        return merged;
    }

    private static ReadOnlyMount AdditionalMount(string hostPath) =>
        new(hostPath, AdditionalTarget(hostPath));

    /// <summary>The last path segment, used to name the mount point inside the container.</summary>
    private static string? AdditionalTargetName(string hostPath)
    {
        var name = Path.GetFileName(hostPath.TrimEnd(Path.DirectorySeparatorChar));
        return string.IsNullOrEmpty(name) || name == "." || name == ".." ? null : name;
    }

    private static string AdditionalTarget(string hostPath) =>
        $"{OpenCodeRun.AdditionalDirectoryRoot}/{AdditionalTargetName(hostPath)
            ?? throw new ArgumentException("root paths cannot be mounted", nameof(hostPath))}";

    public Task<Result<int>> RunAsync(string? directory, string? template, bool allowSwitch, bool dryRun, CancellationToken cancellationToken) =>
        ExecuteAsync(directory, template, allowSwitch, dryRun, rebuild: false, cancellationToken);

    /// <summary>Rebuilds the template image from scratch and runs in a fresh container.</summary>
    public Task<Result<int>> RebuildAsync(string? directory, string? template, bool allowSwitch, bool dryRun, CancellationToken cancellationToken) =>
        ExecuteAsync(directory, template, allowSwitch, dryRun, rebuild: true, cancellationToken);

    private async Task<Result<int>> ExecuteAsync(
        string? directory,
        string? template,
        bool allowSwitch,
        bool dryRun,
        bool rebuild,
        CancellationToken cancellationToken)
    {
        var run = await PrepareAsync(directory, template, allowSwitch, cancellationToken);
        if (!run.IsSuccess)
        {
            return run.Failure!.Value;
        }

        var openCodeRun = run.Value!.Run;
        if (dryRun)
        {
            var selectedTemplate = run.Value!.Template;
            output.WriteLine(selectedTemplate is null
                ? "# no template"
                : $"# template: {selectedTemplate}");
            output.WriteLine(string.Join(' ', runtime.Describe(openCodeRun).Select(Quote)));
            return Result<int>.Ok(0);
        }

        if (rebuild)
        {
            var removed = await runtime.RemoveContainerAsync(openCodeRun, cancellationToken);
            if (!removed.IsSuccess)
            {
                return removed.Failure!.Value;
            }
        }

        var ownership = await runtime.EnsureVolumeOwnedAsync(openCodeRun, cancellationToken);
        if (!ownership.IsSuccess)
        {
            return ownership.Failure!.Value;
        }

        return Result<int>.Ok(await runtime.RunInteractiveAsync(openCodeRun, cancellationToken));
    }

    /// <summary>Runs a command inside the project's running container.</summary>
    public async Task<Result<int>> ExecAsync(
        string? directory,
        IReadOnlyList<string> command,
        CancellationToken cancellationToken)
    {
        var run = await PrepareAsync(directory, template: null, allowSwitch: false, cancellationToken);
        if (!run.IsSuccess)
        {
            return run.Failure!.Value;
        }

        // The container is started by `och`, but repairing ownership here keeps
        // `exec` usable when the volume predates an image or user change.
        var ownership = await runtime.EnsureVolumeOwnedAsync(run.Value!.Run, cancellationToken);
        if (!ownership.IsSuccess)
        {
            return ownership.Failure!.Value;
        }

        return Result<int>.Ok(await runtime.ExecAsync(run.Value!.Run, command, cancellationToken));
    }

    /// <summary>
    /// Copies a built-in template into the user template directory so it can be customised.
    /// The copy shadows the built-in, so the user edits their own files from then on. With
    /// <paramref name="toProject"/>, the copy goes into the project's committed
    /// <c>och-template/</c> instead, so it travels with the project.
    /// </summary>
    public Result<int> CopyTemplate(string? name, bool toProject = false, string? directory = null)
    {
        if (name is null)
        {
            return Failure.Usage("no template name given; usage: och copy-template <name>");
        }

        if (toProject)
        {
            var projectDirectory = ResolveDirectory(directory);
            if (!fileSystem.DirectoryExists(projectDirectory))
            {
                return Failure.Usage($"project directory does not exist: {projectDirectory}");
            }

            var copiedToProject = templates.CopyToProject(name, projectDirectory);
            if (!copiedToProject.IsSuccess)
            {
                return copiedToProject.Failure!.Value;
            }

            output.WriteLine($"Copied built-in template '{name}' to {copiedToProject.Value}.");
            output.WriteLine("Commit och-template/, edit it, then run 'och rebuild' to use the changes.");
            return Result<int>.Ok(0);
        }

        var copied = templates.CopyToUser(name);
        if (!copied.IsSuccess)
        {
            return copied.Failure!.Value;
        }

        output.WriteLine($"Copied built-in template '{name}' to {copied.Value}.");
        output.WriteLine("Edit it, then run 'och rebuild' to use the changes.");
        return Result<int>.Ok(0);
    }

    /// <summary>Prints the project's container, volume, template, and image. Never builds.</summary>
    public Result<int> Info(string? directory)
    {
        var described = Describe(directory);
        if (!described.IsSuccess)
        {
            return described.Failure!.Value;
        }

        var resolvedProject = described.Value!;
        var project = resolvedProject.Project;
        var projectTemplate = resolvedProject.ProjectTemplate;
        var configured = resolvedProject.ConfiguredTemplate;

        var templateLabel = projectTemplate is not null
            ? $"{Template.ProjectName} (och-template/)"
            : configured ?? "(none)";
        var image = projectTemplate is not null
            ? projectTemplate.ImageTag
            : configured is null
                ? OpenCodeRun.DefaultImage
                : $"och-template-{configured}";

        output.WriteLine($"project:   {project.Directory}");
        output.WriteLine($"template:  {templateLabel}");
        if (projectTemplate is not null && configured is not null)
        {
            output.WriteLine($"configured:{configured} (superseded by och-template/)");
        }

        output.WriteLine($"image:     {image}");
        output.WriteLine($"container: {project.ContainerName}");
        output.WriteLine($"volume:    {project.VolumeName}");
        foreach (var additional in project.Config.AdditionalDirectories)
        {
            output.WriteLine($"read-only: {additional} -> {AdditionalTarget(additional)}");
        }

        return Result<int>.Ok(0);
    }

    /// <summary>
    /// Removes the project's container, optionally its volume too. Leaves <c>.och/</c> alone,
    /// so the same project can be recreated with a fresh container.
    /// </summary>
    public async Task<Result<int>> DestroyAsync(string? directory, bool removeVolumes, CancellationToken cancellationToken)
    {
        var described = Describe(directory);
        if (!described.IsSuccess)
        {
            return described.Failure!.Value;
        }

        var project = described.Value!.Project;
        var openCodeRun = new OpenCodeRun
        {
            Image = OpenCodeRun.DefaultImage,
            ProjectDirectory = project.Directory,
            ContainerName = project.ContainerName,
            VolumeName = project.VolumeName,
            Uid = environment.Uid,
            Gid = environment.Gid,
            Secrets = new SecretInputs(null, null, null),
        };

        var removed = await runtime.RemoveContainerAsync(openCodeRun, cancellationToken);
        if (!removed.IsSuccess)
        {
            return removed.Failure!.Value;
        }

        output.WriteLine($"Removed container '{openCodeRun.ContainerName}'.");

        if (removeVolumes)
        {
            var volume = await runtime.RemoveVolumeAsync(openCodeRun, cancellationToken);
            if (!volume.IsSuccess)
            {
                return volume.Failure!.Value;
            }

            output.WriteLine($"Removed volume '{openCodeRun.VolumeName}'.");
        }

        return Result<int>.Ok(0);
    }

    /// <summary>Loads the project and resolves its templates. Never builds or mounts anything.</summary>
    private Result<ResolvedProject> Describe(string? directory)
    {
        var projectDirectory = ResolveDirectory(directory);
        if (!fileSystem.DirectoryExists(projectDirectory))
        {
            return Failure.Usage($"project directory does not exist: {projectDirectory}");
        }

        var opened = projects.Open(projectDirectory);
        if (!opened.IsSuccess)
        {
            return opened.Failure!.Value.Kind == FailureKind.NotInitialized
                ? new Failure(
                    FailureKind.NotInitialized,
                    $"{opened.Failure!.Value.Message}{Environment.NewLine}hint: run 'och init {projectDirectory}' first.")
                : opened.Failure!.Value;
        }

        var project = opened.Value!;

        var projectTemplate = templates.FindProject(projectDirectory);
        if (!projectTemplate.IsSuccess)
        {
            return projectTemplate.Failure!.Value;
        }

        var configured = project.Config.Template;
        if (projectTemplate.Value is null && configured is not null && templates.Find(configured) is null)
        {
            return UnknownTemplate(configured);
        }

        return Result<ResolvedProject>.Ok(new ResolvedProject(project, projectTemplate.Value, configured));
    }

    /// <summary>A loaded project plus its templates: the committed one, and any configured name.</summary>
    private sealed record ResolvedProject(Project Project, Template? ProjectTemplate, string? ConfiguredTemplate);

    /// <summary>Loads the project, resolves its template, builds its image, and builds the run.</summary>
    private async Task<Result<(OpenCodeRun Run, string? Template)>> PrepareAsync(
        string? directory,
        string? template,
        bool allowSwitch,
        CancellationToken cancellationToken)
    {
        var described = Describe(directory);
        if (!described.IsSuccess)
        {
            return described.Failure!.Value;
        }

        var resolvedProject = described.Value!;
        var project = resolvedProject.Project;

        var selection = ResolveTemplate(resolvedProject, template, allowSwitch);
        if (!selection.IsSuccess)
        {
            return selection.Failure!.Value;
        }

        var resolved = selection.Value;
        if (resolved is not null)
        {
            WarnIfShadowed(resolved.Name);
        }

        var image = resolved is null
            ? Result<string?>.Ok(null)
            : await images.EnsureImageAsync(resolved, cancellationToken);

        if (!image.IsSuccess)
        {
            return image.Failure!.Value;
        }

        var allowShell = resolved?.AllowShell ?? false;

        return Result<(OpenCodeRun Run, string? Template)>.Ok((new OpenCodeRun
        {
            Image = image.Value ?? OpenCodeRun.DefaultImage,
            UseImageEntrypoint = image.Value is not null,
            AgentsFile = resolved?.AgentsFile,
            ShmSize = resolved?.ShmSize,
            ReadOnlyMounts = [.. project.Config.AdditionalDirectories.Select(AdditionalMount)],
            ProjectDirectory = project.Directory,
            ContainerName = project.ContainerName,
            VolumeName = project.VolumeName,
            Uid = environment.Uid,
            Gid = environment.Gid,
            Secrets = MergeKeys(resolved, config.Ensure(allowShell, resolved?.OpencodeConfig)),
            Environment = new Dictionary<string, string>
            {
                ["TERM"] = environment.GetVariable("TERM") ?? "xterm-256color",
            },
        }, resolved?.Name));
    }

    /// <summary>
    /// A template's keys directory and env file still replace the user-level ones. Its
    /// <c>opencode.json</c> does not: that is merged into the system config by
    /// <see cref="Config.IOpenCodeHereConfigStore.Ensure"/>, so the user's own config is never
    /// replaced. The user's config is mounted as-is.
    /// </summary>
    private static SecretInputs MergeKeys(Template? template, SecretInputs user) =>
        template is null
            ? user
            : user with
            {
                OpencodeConfigPath = user.OpencodeConfigPath,
                KeysDirectory = template.KeysDirectory ?? user.KeysDirectory,
                SecretsEnvPath = template.EnvFile ?? user.SecretsEnvPath,
            };

    /// <summary>
    /// Picks the template to run. A project-defined template always wins: naming another
    /// template is refused, and a previously configured one prompts (once) before the project
    /// template replaces it. Otherwise the named template is used, persisting a switch the
    /// user agrees to.
    /// </summary>
    private Result<Template?> ResolveTemplate(ResolvedProject resolved, string? requested, bool allowSwitch)
    {
        var configured = resolved.ConfiguredTemplate;
        var project = resolved.Project;

        if (resolved.ProjectTemplate is { } projectTemplate)
        {
            if (requested is not null)
            {
                return Failure.Usage(
                    $"'{project.Directory}' uses its own template (och-template/); "
                    + "remove it to switch templates");
            }

            // A previously chosen named template is superseded by the committed one. Confirm
            // once so a plain `och` does not silently change environment; the answer is not
            // persisted, so deleting och-template/ does not fall back to the old template.
            if (configured is not null && !allowSwitch)
            {
                var confirmed = confirmation.Confirm(
                    $"project now defines och-template/; replace the configured template '{configured}'? [y/N] ");
                if (!confirmed.IsSuccess)
                {
                    return confirmed.Failure!.Value;
                }

                if (!confirmed.Value)
                {
                    output.WriteError($"project keeps template '{configured}'; remove och-template/ to use it.");
                    return new Failure(FailureKind.Generic, string.Empty);
                }
            }

            return Result<Template?>.Ok(projectTemplate);
        }

        if (requested is null)
        {
            return Result<Template?>.Ok(configured is null ? null : templates.Find(configured));
        }

        var requestedTemplate = templates.Find(requested);
        if (requestedTemplate is null)
        {
            return UnknownTemplate(requested);
        }

        if (configured == requested)
        {
            return Result<Template?>.Ok(requestedTemplate);
        }

        if (configured is not null && !allowSwitch)
        {
            var confirmed = confirmation.Confirm(
                $"project uses template '{configured}'; switch to '{requested}'? [y/N] ");
            if (!confirmed.IsSuccess)
            {
                return confirmed.Failure!.Value;
            }

            if (!confirmed.Value)
            {
                output.WriteError($"template not switched; project keeps '{configured}'.");
                return new Failure(FailureKind.Generic, string.Empty);
            }
        }

        return projects.SaveTemplate(project, requested).IsSuccess
            ? InformTemplate(requestedTemplate)
            : Failure.Generic($"could not save template for {project.Directory}");
    }

    private Failure UnknownTemplate(string name) =>
        Failure.Usage(
            $"unknown template '{name}' (available: {string.Join(", ", templates.Available)}"
            + $"; or commit one in och-template/ for this project)");

    /// <summary>Tells the user when their own template replaces a built-in one of the same name.</summary>
    private void WarnIfShadowed(string? name)
    {
        if (name is not null && templates.ShadowsBuiltIn(name))
        {
            output.WriteError($"template '{name}' is a user template overriding the built-in one.");
        }
    }

    private Result<int> Inform(string message)
    {
        output.WriteLine(message);
        return Result<int>.Ok(0);
    }

    private Result<Template?> InformTemplate(Template template)
    {
        output.WriteError($"Using template '{template.Name}'.");
        return Result<Template?>.Ok(template);
    }

    /// <summary>Quotes an argument for a POSIX shell, leaving ordinary tokens bare.</summary>
    private static string Quote(string value) =>
        value.Length > 0 && value.All(c => char.IsLetterOrDigit(c) || "-_./:=@,+".Contains(c, StringComparison.Ordinal))
            ? value
            : $"'{value.Replace("'", "'\\''", StringComparison.Ordinal)}'";

    private string ResolveDirectory(string? directory) =>
        Path.GetFullPath(directory ?? environment.CurrentDirectory);
}
