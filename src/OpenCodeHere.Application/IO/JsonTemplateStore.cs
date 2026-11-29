using System.Text.Json;
using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Results;
using OpenCodeHere.Core.Templates;

namespace OpenCodeHere.Application.IO;

/// <summary>
/// Resolves templates from the data directory first, then the config directory, so a
/// user-authored template can shadow a built-in of the same name.
/// </summary>
public sealed class JsonTemplateStore(OchPaths paths, IFileSystem fileSystem) : ITemplateStore
{
    private const UnixFileMode DirectoryMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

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
        IsBuiltIn(name)
        && fileSystem.FileExists(Path.Combine(paths.UserTemplates, name, "template.json"));

    public bool IsBuiltIn(string name) =>
        fileSystem.FileExists(Path.Combine(paths.Templates, name, "template.json"));

    public Result<string> CopyToUser(string name)
    {
        var source = Path.Combine(paths.Templates, name);
        if (!IsBuiltIn(name))
        {
            return Failure.Usage($"'{name}' is not a built-in template (built in: {string.Join(", ", BuiltIns)})");
        }

        var destination = Path.Combine(paths.UserTemplates, name);
        if (fileSystem.DirectoryExists(destination) || fileSystem.FileExists(destination))
        {
            return Failure.Usage(
                $"'{destination}' already exists; edit it directly or remove it first");
        }

        try
        {
            fileSystem.CreateDirectory(destination, DirectoryMode);
            foreach (var file in fileSystem.EnumerateFiles(source))
            {
                var relative = Path.GetRelativePath(source, file);
                var target = Path.Combine(destination, relative);
                fileSystem.CreateDirectory(Path.GetDirectoryName(target)!, DirectoryMode);
                fileSystem.WriteAllText(target, fileSystem.ReadAllText(file));

                if (target.EndsWith(".sh", StringComparison.Ordinal))
                {
                    fileSystem.SetUnixFileMode(target,
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                        | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                }
            }

            return Result<string>.Ok(destination);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failure.Generic($"could not copy template to {destination}: {exception.Message}");
        }
    }

    /// <summary>The shipped template names, from the data directory that <c>och</c> extracts into.</summary>
    private IEnumerable<string> BuiltIns =>
        fileSystem.DirectoryExists(paths.Templates)
            ? Directory.EnumerateDirectories(paths.Templates)
                .Where(d => fileSystem.FileExists(Path.Combine(d, "template.json")))
                .Select(d => Path.GetFileName(d))
                .OfType<string>()
            : [];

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
