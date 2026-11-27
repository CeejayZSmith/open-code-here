using System.Diagnostics.CodeAnalysis;

namespace Och.Application.Templates;

/// <summary>
/// Pure string expansion for template paths: <c>${PROJECT}</c> -> project dir and a
/// leading <c>~</c>/<c>~/</c> -> home. No filesystem access here.
/// </summary>
public static class PathExpander
{
    public static string Expand(string path, string projectDir, string homeDirectory)
    {
        var result = path.Replace("${PROJECT}", projectDir, StringComparison.Ordinal);

        if (result == "~")
        {
            return homeDirectory;
        }

        if (result.StartsWith("~/", StringComparison.Ordinal))
        {
            result = Path.Combine(homeDirectory, result[2..]);
        }

        return result;
    }

    /// <summary>Turn a relative source into an absolute path under the given base (e.g. template folder).</summary>
    public static string ResolveRelative(string path, string baseDirectory) =>
        Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(baseDirectory, path));

    [ExcludeFromCodeCoverage]
    public static bool ContainsPlaceholder(string path) =>
        path.Contains("${PROJECT}", StringComparison.Ordinal) ||
        path.StartsWith('~');
}
