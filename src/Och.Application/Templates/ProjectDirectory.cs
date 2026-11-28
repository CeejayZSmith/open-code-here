namespace Och.Application.Templates;

/// <summary>
/// Pure path handling for paths inside the project: <c>Assets</c>, <c>.och</c>,
/// <c>${PROJECT}/x</c> and <c>~/x</c>. No filesystem access.
/// </summary>
public static class ProjectDirectory
{
    /// <summary>Absolute host path for a project-relative path.</summary>
    public static string Resolve(string projectDir, string path, string homeDirectory)
    {
        var trimmed = path.Trim();
        if (trimmed is "." or "")
        {
            return projectDir;
        }

        var absolute = trimmed.StartsWith("${PROJECT}", StringComparison.Ordinal) ||
                       trimmed.StartsWith('~') ||
                       Path.IsPathRooted(trimmed)
            ? trimmed
            : Path.Combine(projectDir, trimmed);

        return PathExpander.Expand(absolute, projectDir, homeDirectory);
    }

    /// <summary>Container path (under <c>/workspace/main</c>) a project-relative path maps to.</summary>
    public static string ContainerPath(string relative)
    {
        var trimmed = relative.Trim().Trim('/');
        return trimmed is "" or "." ? "/workspace/main" : "/workspace/main/" + trimmed.Replace('\\', '/');
    }

    /// <summary>Normalised project-relative path (<c>./Temp/</c> -&gt; <c>Temp</c>).</summary>
    public static string Normalize(string relative) =>
        relative.Trim().Trim('/').Replace('\\', '/');

    /// <summary>Filesystem-safe name for a project path (<c>My Game/Temp</c> -&gt; <c>My-Game-Temp</c>).</summary>
    public static string PrivateName(string relative) =>
        Normalize(relative)
            .Replace('/', '-')
            .Replace(' ', '-')
            .Trim('.', '-');
}
