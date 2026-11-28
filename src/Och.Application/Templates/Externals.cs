using Och.Application.Models;

namespace Och.Application.Templates;

/// <summary>
/// Turns <c>-d</c> directories into read-only external mounts with a stable, collision-free
/// container path. Lives here (pure) so the run assembler and state persistence agree.
/// </summary>
public static class Externals
{
    public static IReadOnlyList<ExternalMount> Resolve(IReadOnlyList<string> directories)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<ExternalMount>();
        foreach (var dir in directories)
        {
            var full = Path.GetFullPath(dir);
            var name = Path.GetFileName(full.TrimEnd('/'));
            if (name.Length == 0)
            {
                name = "root";
            }

            // Two different -d flags with the same folder name must not share a mount.
            var unique = name;
            for (var i = 2; !used.Add(unique); i++)
            {
                unique = $"{name}-{i}";
            }

            result.Add(new ExternalMount
            {
                Source = full,
                Target = $"/workspace/external/{unique}",
                Readonly = true,
            });
        }

        return result;
    }
}
