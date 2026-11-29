using System.Text.Json;
using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Templates;

namespace OpenCodeHere.Application.IO;

/// <summary>
/// Resolves templates from <c>$XDG_DATA_HOME/och/templates</c> (default
/// <c>~/.local/share/och/templates</c>) and then <c>$XDG_CONFIG_HOME/och/templates</c>.
/// </summary>
public sealed class JsonTemplateStore(IEnvironment environment, IFileSystem fileSystem) : ITemplateStore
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

    private IEnumerable<string> Roots =>
    [
        Path.Combine(Base("XDG_DATA_HOME", ".local", "share"), "och", "templates"),
        Path.Combine(Base("XDG_CONFIG_HOME", ".config"), "och", "templates"),
    ];

    /// <summary>
    /// A template's env file is user data, so it lives in the config-dir template
    /// (<c>~/.config/och/templates/&lt;name&gt;/.env</c>) rather than next to a built-in.
    /// </summary>
    private string? EnvFor(string name) =>
        Existing(Path.Combine(Base("XDG_CONFIG_HOME", ".config"), "och", "templates", name, ".env"));

    private string Base(string variable, params string[] fallback) =>
        environment.GetVariable(variable) is { Length: > 0 } xdg
            ? xdg
            : Path.Combine([environment.GetVariable("HOME") ?? "~", .. fallback]);

    private string? Existing(string path) =>
        fileSystem.FileExists(path) || fileSystem.DirectoryExists(path) ? path : null;
}
