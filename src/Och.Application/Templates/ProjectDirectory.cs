using System.Text.RegularExpressions;
using Och.Application.Abstractions;

namespace Och.Application.Templates;

/// <summary>
/// Pure path resolution for paths inside the project: <c>Assets</c>, <c>.och</c>,
/// <c>${PROJECT}/x</c> and <c>~/x</c>, plus project-root globs such as <c>*.csproj</c>.
/// No filesystem access.
/// </summary>
public static partial class ProjectDirectory
{
    /// <summary>Absolute host path for a project-relative path.</summary>
    public static string Resolve(string projectDir, string path, string homeDirectory)
    {
        var trimmed = path.Trim();
        var absolute = trimmed.StartsWith("${PROJECT}", StringComparison.Ordinal) ||
                       trimmed.StartsWith('~') ||
                       Path.IsPathRooted(trimmed)
            ? trimmed
            : Path.Combine(projectDir, trimmed);

        return PathExpander.Expand(absolute, projectDir, homeDirectory);
    }

    /// <summary>Container path (under <c>/workspace/main</c>) a project-relative path maps to.</summary>
    public static string ContainerPath(string relative) =>
        "/workspace/main/" + relative.Trim().Trim('/').Replace('\\', '/');

    /// <summary>True for a project-root glob such as <c>*.csproj</c>.</summary>
    public static bool IsPattern(string path) => path.Contains('*') || path.Contains('?');

    /// <summary>
    /// Resolve a root glob to one source per matching file (absolute paths, sorted). Returns
    /// empty when nothing matches, so a template can safely mirror optional files.
    /// </summary>
    public static IReadOnlyList<string> ExpandFiles(IFileSystem fs, string projectDir, string pattern)
    {
        var regex = new Regex(
            "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        return fs.EnumerateFiles(projectDir)
            .Where(f => regex.IsMatch(Path.GetFileName(f)))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();
    }
}
