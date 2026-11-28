using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.Projects;
using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Core.OpenCode;

/// <summary>The <c>och</c> use cases: initialize a project and run opencode inside its container.</summary>
public sealed class OpenCodeRunner(
    IProjectStore projects,
    IOpenCodeHereConfigStore config,
    IContainerRuntime runtime,
    IEnvironment environment,
    IFileSystem fileSystem,
    ICliWriter output)
{
    /// <summary>Creates <c>.och/</c> for a project. Does nothing if it already exists.</summary>
    public Result<int> Init(string? directory)
    {
        var projectDirectory = ResolveDirectory(directory);
        if (!fileSystem.DirectoryExists(projectDirectory))
        {
            return Failure.Usage($"project directory does not exist: {projectDirectory}");
        }

        if (projects.Exists(projectDirectory))
        {
            output.WriteError($"'{projectDirectory}' is already an OpenCodeHere project.");
            return 0;
        }

        var initialized = projects.Init(projectDirectory);
        if (!initialized.IsSuccess)
        {
            return initialized.Failure!.Value;
        }

        output.WriteLine($"Initialized empty OpenCodeHere project in {Path.Combine(projectDirectory, ".och")}");
        return 0;
    }

    public async Task<Result<int>> RunAsync(string? directory, bool dryRun, CancellationToken cancellationToken)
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
        var run = new OpenCodeRun
        {
            Image = OpenCodeRun.DefaultImage,
            ProjectDirectory = projectDirectory,
            ContainerName = project.ContainerName,
            VolumeName = project.VolumeName,
            Uid = environment.Uid,
            Gid = environment.Gid,
            Secrets = config.Ensure(),
            Environment = new Dictionary<string, string>
            {
                ["TERM"] = environment.GetVariable("TERM") ?? "xterm-256color",
            },
        };

        if (dryRun)
        {
            output.WriteLine(string.Join(' ', runtime.Describe(run).Select(Quote)));
            return 0;
        }

        var ownership = await runtime.EnsureVolumeOwnedAsync(run, cancellationToken);
        if (!ownership.IsSuccess)
        {
            return ownership.Failure!.Value;
        }

        return await runtime.RunInteractiveAsync(run, cancellationToken);
    }

    /// <summary>Quotes an argument for a POSIX shell, leaving ordinary tokens bare.</summary>
    private static string Quote(string value) =>
        value.Length > 0 && value.All(c => char.IsLetterOrDigit(c) || "-_./:=@,+".Contains(c, StringComparison.Ordinal))
            ? value
            : $"'{value.Replace("'", "'\\''", StringComparison.Ordinal)}'";

    private string ResolveDirectory(string? directory) =>
        Path.GetFullPath(directory ?? environment.CurrentDirectory);
}
