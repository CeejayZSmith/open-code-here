using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.Application.Docker;

/// <summary>All docker argv construction. The dry-run output comes from the same code that runs.</summary>
public static class DockerArgvBuilder
{
    private const string ConfigTarget = "/och/.config/opencode/opencode.json";
    private const string AgentsTarget = "/och/.config/opencode/AGENTS.md";
    private const string KeysTarget = "/run/och/keys";

    /// <summary>
    /// Where a template's <c>opencode.json</c> is mounted. Deliberately not the user's config
    /// path: opencode merges system config under the user's, so a template can contribute the
    /// ocCode-provided defaults (such as the DSML recovery plugin) without hiding the providers,
    /// model and credentials the user configured in <c>~/.config/och/opencode.json</c>.
    /// </summary>
    private const string TemplateConfigTarget = BaselinePolicy.ContainerPath;


    /// <summary>
    /// The one-off container that hands a fresh volume to the run user. This is the only
    /// step that runs as root, it chowns the volume and nothing else, and the marker means
    /// it happens once per volume rather than on every command.
    /// </summary>
    public static IReadOnlyList<string> Ownership(OpenCodeRun run) =>
    [
        "docker", "run", "--rm", "--user", "0:0",
        "--entrypoint", "sh",
        "-v", $"{run.VolumeName}:{OpenCodeRun.HomeDirectory}",
        run.Image,
        "-c",
        $"if [ ! -f {OpenCodeRun.HomeDirectory}/.och-prepared ]; then "
        + $"chown -R {run.Uid}:{run.Gid} {OpenCodeRun.HomeDirectory} && "
        + $"touch {OpenCodeRun.HomeDirectory}/.och-prepared && "
        + $"chown {run.Uid}:{run.Gid} {OpenCodeRun.HomeDirectory}/.och-prepared; fi",
    ];

    /// <summary>Runs a command inside the already-running project container.</summary>
    public static IReadOnlyList<string> Exec(OpenCodeRun run, IReadOnlyList<string> command) =>
        ["docker", "exec", "-it", run.ContainerName, .. command];

    /// <summary>Removes the prepared marker so the next ownership pass runs the full chown.</summary>
    public static IReadOnlyList<string> ForgetPrepared(OpenCodeRun run) =>
    [
        "docker", "run", "--rm", "--user", "0:0",
        "--entrypoint", "sh",
        "-v", $"{run.VolumeName}:{OpenCodeRun.HomeDirectory}",
        run.Image,
        "-c", $"rm -f {OpenCodeRun.HomeDirectory}/.och-prepared",
    ];

    /// <summary>
    /// Checks everything a run needs to write: HOME and the config/data directories the
    /// entrypoint and opencode use. Prints "prepared" only when all of them are writable.
    /// </summary>
    public static IReadOnlyList<string> VolumeIsPrepared(OpenCodeRun run) =>
    [
        "docker", "run", "--rm", "--user", $"{run.Uid}:{run.Gid}",
        "--entrypoint", "sh",
        "-e", $"HOME={OpenCodeRun.HomeDirectory}",
        "-v", $"{run.VolumeName}:{OpenCodeRun.HomeDirectory}",
        run.Image,
        "-c",
        "set -e; "
        + "mkdir -p \"$HOME/.config/opencode\" \"$HOME/.local/share\" \"$HOME/.cache\"; "
        + "touch \"$HOME/.och-writable\" \"$HOME/.config/opencode/.probe\"; "
        + "echo prepared",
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

        foreach (var mount in run.ReadOnlyMounts)
        {
            argv.Add("-v");
            argv.Add($"{mount.HostPath}:{mount.ContainerPath}:ro");
        }

        if (run.ShmSize is { } shm)
        {
            argv.Add("--shm-size");
            argv.Add(shm);
        }

        foreach (var (name, value) in run.Environment)
        {
            argv.Add("-e");
            argv.Add($"{name}={value}");
        }

        if (run.Secrets.BaselineConfigPath is { } baseline)
        {
            argv.Add("-v");
            argv.Add($"{baseline}:{BaselinePolicy.ContainerPath}:ro");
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

        if (run.AgentsFile is { } agents)
        {
            argv.Add("-v");
            argv.Add($"{agents}:{AgentsTarget}:ro");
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

        // Stock image: its entrypoint is already opencode. Template images bring their
        // own entrypoint, which does setup and then execs opencode.
        if (!run.UseImageEntrypoint)
        {
            argv.Add("--entrypoint");
            argv.Add("opencode");
        }

        argv.Add(run.Image);

        return argv;
    }
}
