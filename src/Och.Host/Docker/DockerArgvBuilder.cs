using Och.Core.OpenCode;

namespace Och.Host.Docker;

/// <summary>All docker argv construction. The dry-run output comes from the same code that runs.</summary>
public static class DockerArgvBuilder
{
    private const string ConfigTarget = "/och/.config/opencode/opencode.json";
    private const string KeysTarget = "/run/och/keys";

    /// <summary>The one-off container that hands a fresh volume to the run user.</summary>
    public static IReadOnlyList<string> Ownership(OpenCodeRun run) =>
    [
        "docker", "run", "--rm", "--user", "0:0",
        "--entrypoint", "sh",
        "-v", $"{run.VolumeName}:{OpenCodeRun.HomeDirectory}",
        run.Image,
        "-c", $"chown -R {run.Uid}:{run.Gid} {OpenCodeRun.HomeDirectory}",
    ];

    /// <summary>The interactive opencode container.</summary>
    public static IReadOnlyList<string> Run(OpenCodeRun run)
    {
        var argv = new List<string>
        {
            "docker", "run", "--rm", "-it",
            "--name", run.ContainerName,
            "--user", $"{run.Uid}:{run.Gid}",
            "--security-opt", "no-new-privileges",
            "-e", $"HOME={OpenCodeRun.HomeDirectory}",
            "-v", $"{run.ProjectDirectory}:{OpenCodeRun.WorkspaceDirectory}",
            "-v", $"{run.VolumeName}:{OpenCodeRun.HomeDirectory}",
        };

        foreach (var (name, value) in run.Environment)
        {
            argv.Add("-e");
            argv.Add($"{name}={value}");
        }

        if (run.Secrets.OpencodeConfigPath is { } config)
        {
            argv.Add("-v");
            argv.Add($"{config}:{ConfigTarget}:ro");
        }

        if (run.Secrets.KeysDirectory is { } keys)
        {
            argv.Add("-v");
            argv.Add($"{keys}:{KeysTarget}:ro");
        }

        if (run.Secrets.SecretsEnvPath is { } secrets)
        {
            argv.Add("--env-file");
            argv.Add(secrets);
        }

        argv.Add("-w");
        argv.Add(OpenCodeRun.WorkspaceDirectory);
        argv.Add("--label");
        argv.Add("och.managed=true");
        argv.Add("--label");
        argv.Add($"och.project={run.ContainerName}");
        argv.Add("--entrypoint");
        argv.Add("opencode");
        argv.Add(run.Image);

        if (run.SessionId is { } session)
        {
            argv.Add("--session");
            argv.Add(session);
        }

        return argv;
    }

    /// <summary>Lists the most recent session, as JSON, in the same volume.</summary>
    public static IReadOnlyList<string> ListSessions(OpenCodeRun run) =>
    [
        "docker", "run", "--rm",
        "--user", $"{run.Uid}:{run.Gid}",
        "-e", $"HOME={OpenCodeRun.HomeDirectory}",
        "-v", $"{run.VolumeName}:{OpenCodeRun.HomeDirectory}",
        "--entrypoint", "opencode",
        run.Image,
        "session", "list", "--max-count", "1", "--format", "json",
    ];
}
