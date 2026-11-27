using System.Text;
using Och.Application.Models;

namespace Och.Cli.DryRun;

/// <summary>Renders a <see cref="ContainerRunSpec"/> as a human-readable docker run argv.</summary>
public static class DockerArgvFormatter
{
    public static string FormatRun(ContainerRunSpec spec)
    {
        var sb = new StringBuilder("docker run");
        if (spec.AutoRemove)
        {
            sb.Append(" --rm");
        }

        if (spec.Interactive)
        {
            sb.Append(" -it");
        }

        sb.Append(" --user ").Append(spec.Uid).Append(':').Append(spec.Gid);
        sb.Append(" -e HOME=").Append(spec.Home);
        sb.Append(" -w ").Append(spec.WorkingDirectory);

        if (spec.ShmSize is { } shm)
        {
            sb.Append(" --shm-size ").Append(shm);
        }

        if (spec.Name is { } name)
        {
            sb.Append(" --name ").Append(name);
        }

        foreach (var (k, v) in spec.Labels)
        {
            sb.Append(" --label ").Append(k).Append('=').Append(v);
        }

        if (spec.EnvFile is { } envFile)
        {
            sb.Append(" --env-file ").Append(envFile);
        }

        if (spec.Environment is { Count: > 0 } env)
        {
            foreach (var key in env.Keys)
            {
                sb.Append(" -e ").Append(key);
            }
        }

        foreach (var m in spec.Mounts)
        {
            var source = m.Source ?? m.VolumeName;
            sb.Append(" -v ").Append(source).Append(':').Append(m.Target);
            if (m.Readonly)
            {
                sb.Append(":ro");
            }
        }

        sb.Append(' ').Append(spec.Image);
        foreach (var c in spec.Command)
        {
            sb.Append(' ').Append(Quote(c));
        }

        return sb.ToString();
    }

    private static string Quote(string arg) =>
        arg.Any(char.IsWhiteSpace) ? $"'{arg}'" : arg;
}
