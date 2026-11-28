using System.Text.Json;
using Och.Core.Abstractions;
using Och.Core.Config;
using Och.Core.Projects;
using Och.Core.Results;
using Och.Core.Sessions;

namespace Och.Core.OpenCode;

/// <summary>The <c>och</c> use case: prepare a project and run opencode inside its container.</summary>
public sealed class OpenCodeRunner(
    IProjectStore projects,
    IOchConfigStore config,
    IContainerRuntime runtime,
    IEnvironment environment,
    IFileSystem fileSystem,
    ICliWriter output)
{
    public async Task<Result<bool>> RunAsync(
        string? directory,
        bool newSession,
        bool dryRun,
        CancellationToken cancellationToken)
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

        var sessionId = SessionResolver.Resolve(null, project.State, newSession);
        var secrets = config.Ensure();

        var run = new OpenCodeRun
        {
            Image = OpenCodeRun.DefaultImage,
            ProjectDirectory = projectDirectory,
            ContainerName = project.ContainerName,
            VolumeName = project.VolumeName,
            Uid = environment.Uid,
            Gid = environment.Gid,
            SessionId = sessionId,
            Secrets = secrets,
            Environment = new Dictionary<string, string>
            {
                ["TERM"] = environment.GetVariable("TERM") ?? "xterm-256color",
            },
        };

        if (dryRun)
        {
            output.WriteLine(string.Join(' ', runtime.Describe(run).Select(Quote)));
            return Result<bool>.Ok(true);
        }

        var ownership = await runtime.EnsureVolumeOwnedAsync(run, cancellationToken);
        if (!ownership.IsSuccess)
        {
            return ownership.Failure!.Value;
        }

        var exitCode = await runtime.RunInteractiveAsync(run, cancellationToken);

        if (exitCode == 0 && await runtime.CaptureLatestSessionAsync(run, cancellationToken) is { } latest)
        {
            if (!projects.SaveState(project, project.State with { LastSession = latest }).IsSuccess)
            {
                output.WriteError($"warning: could not save session {latest}");
            }
        }

        return Result<bool>.Ok(exitCode == 0);
    }

    /// <summary>Quotes an argument for a POSIX shell, leaving ordinary tokens bare.</summary>
    private static string Quote(string value) =>
        value.Length > 0 && value.All(c => char.IsLetterOrDigit(c) || "-_./:=@,+".Contains(c, StringComparison.Ordinal))
            ? value
            : $"'{value.Replace("'", "'\\''", StringComparison.Ordinal)}'";

    /// <summary>Extracts the first session <c>id</c> from <c>opencode session list --format json</c>.</summary>
    public static string? ParseSessionId(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Array && document.RootElement.GetArrayLength() > 0)
            {
                document.RootElement[0].TryGetProperty("id", out var id);
                return id.ValueKind == JsonValueKind.String ? id.GetString() : null;
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
