using System.Security.Cryptography;
using System.Text;
using Och.Application.Models;

namespace Och.Application.Templates;

/// <summary>
/// Deterministic identifiers derived from a project path: container name, project label
/// hash, and default volume names. Pure functions so tests don't need Docker.
/// </summary>
public static class ProjectIdentity
{
    /// <summary>Stable short hash (12 hex chars) of the absolute project directory.</summary>
    public static string Hash(string projectDir)
    {
        var normalized = Path.GetFullPath(projectDir).TrimEnd('/');
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(bytes)[..12].ToLowerInvariant();
    }

    public static string ContainerName(string projectDir) => $"och-{Hash(projectDir)}";

    /// <summary>Namespaced named-volume name for a template volume.</summary>
    public static string VolumeName(string templateName, string volumeName) =>
        $"och-{templateName}-{volumeName}";

    public static string ImageTag(Template template)
    {
        var name = template.Name ?? "template";
        return $"och-{name.ToLowerInvariant()}:latest";
    }

    /// <summary>
    /// Build tag derived from a hash of the base image + Dockerfile contents, so recipe
    /// changes rebuild automatically. Shared by the real and dry-run registries.
    /// </summary>
    public static string RecipeTag(Template template, string dockerfilePath, string dockerfileContents)
    {
        var sb = new StringBuilder();
        sb.Append("base:").Append(template.Image.Base ?? string.Empty).Append('\n');
        sb.Append("dockerfile:").Append(Path.GetFileName(dockerfilePath)).Append('\n');
        sb.Append(dockerfileContents);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())))[..12].ToLowerInvariant();
        return $"och-{(template.Name ?? "template").ToLowerInvariant()}:{hash}";
    }
}
