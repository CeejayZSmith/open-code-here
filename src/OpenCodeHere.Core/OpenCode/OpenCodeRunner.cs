using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.Projects;
using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Core.OpenCode;

/// <summary>The <c>och</c> use case: prepare a project and run opencode inside its container.</summary>
public sealed class OpenCodeRunner(
    IProjectStore projects,
    IOpenCodeHereConfigStore config,
    IContainerRuntime runtime,
    IEnvironment environment,
    IFileSystem fileSystem,
    ICliWriter output)
{
    public async Task<Result<int>> RunAsync(string? directory, bool dryRun, CancellationToken cancellationToken)
    {
        var projectDirectory = Path.GetFullPath(directory ?? environment.CurrentDirectory);
        if (!fileSystem.DirectoryExists(projectDirectory))
        {
            return Failure.Usage($"project directory does not exist: {projectDirectory}");
        }

        var opened = projects.Open(projectDirectory);
        if (!opened.IsSuccess)
        {
            return opened.Failure!.Value;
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
}
