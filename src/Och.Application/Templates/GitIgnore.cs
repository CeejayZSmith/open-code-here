using System.Text;
using Och.Application.Abstractions;

namespace Och.Application.Templates;

/// <summary>
/// Appends entries to the project's <c>.gitignore</c> without touching anything the user has
/// already written: exact duplicate lines are left alone, and the appended block is labelled.
/// </summary>
public static class GitIgnore
{
    public const string Marker = "# och: build output and state that stays in the container";

    /// <summary>Add any missing <paramref name="entries"/>; returns how many were added.</summary>
    public static int EnsureEntries(IFileSystem fs, string projectDir, IReadOnlyList<string> entries)
    {
        var path = Path.Combine(projectDir, ".gitignore");
        var existing = fs.FileExists(path) ? fs.ReadAllText(path) : string.Empty;
        var present = existing
            .Split('\n')
            .Select(line => line.Trim())
            .ToHashSet(StringComparer.Ordinal);

        var missing = entries
            .Select(e => e.Trim())
            .Where(e => e.Length > 0 && !present.Contains(e))
            .ToList();

        if (missing.Count == 0)
        {
            return 0;
        }

        var sb = new StringBuilder(existing);
        if (existing.Length > 0 && !existing.EndsWith('\n'))
        {
            sb.Append('\n');
        }

        if (!existing.Contains(Marker, StringComparison.Ordinal))
        {
            sb.Append(Marker).Append('\n');
        }

        foreach (var entry in missing)
        {
            sb.Append(entry).Append('\n');
        }

        fs.WriteAllTextAtomic(path, sb.ToString());
        return missing.Count;
    }
}
