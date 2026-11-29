using System.Text.Json;
using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Templates;

namespace OpenCodeHere.Application.IO;

/// <summary>
/// Resolves templates from the data directory first, then the config directory, so a
/// user-authored template can shadow a built-in of the same name.
/// </summary>
public sealed class JsonTemplateStore(OchPaths paths, IFileSystem fileSystem) : ITemplateStore
{
    public IReadOnlyList<string> Available =>
        Roots
            .Where(fileSystem.DirectoryExists)
            .SelectMany(Directory.EnumerateDirectories)
            .Where(directory => fileSystem.FileExists(Path.Combine(directory, "template.json")))
            .Select(directory => Path.GetFileName(directory))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

    public Template? Find(string name)
    {
        var directory = Roots.Select(root => Path.Combine(root, name)).FirstOrDefault(fileSystem.DirectoryExists);
        if (directory is null)
        {
            return null;
        }

        var manifest = Path.Combine(directory, "template.json");
        if (!fileSystem.FileExists(manifest))
        {
            return null;
        }

        // Parse now so a malformed manifest fails loudly instead of silently.
        var parsed = JsonSerializer.Deserialize(
            fileSystem.ReadAllText(manifest), TemplateManifestJsonContext.Default.TemplateManifest);

        return new Template(
            Name: name,
            Directory: directory,
            Dockerfile: Existing(Path.Combine(directory, "Dockerfile")),
            OpencodeConfig: Existing(Path.Combine(directory, "opencode.json")),
            KeysDirectory: Existing(Path.Combine(directory, "keys")),
            EnvFile: EnvFor(name),
            AgentsFile: Existing(Path.Combine(directory, "AGENTS.md")),
            ShmSize: parsed?.ShmSize);
    }

    public bool ShadowsBuiltIn(string name) =>
        fileSystem.FileExists(Path.Combine(paths.Templates, name, "template.json"))
        && fileSystem.FileExists(Path.Combine(paths.UserTemplates, name, "template.json"));

    // User templates come first so a user-authored template shadows a built-in of the
    // same name (the user is warned when this happens).
    private IEnumerable<string> Roots => [paths.UserTemplates, paths.Templates];

    /// <summary>
    /// A template's env file is user data, so it lives in the config-dir template
    /// (<c>~/.config/och/templates/&lt;name&gt;/.env</c>) rather than next to a built-in.
    /// </summary>
    private string? EnvFor(string name) =>
        Existing(Path.Combine(paths.UserTemplates, name, ".env"));

    private string? Existing(string path) =>
        fileSystem.FileExists(path) || fileSystem.DirectoryExists(path) ? path : null;
}
