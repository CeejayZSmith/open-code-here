using System.Text.Json;
using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Results;
using OpenCodeHere.Core.Templates;

namespace OpenCodeHere.Application.IO;

/// <summary>
/// Resolves templates from the data directory first, then the config directory, so a
/// user-authored template can shadow a built-in of the same name. The project's own
/// committed template (<c>och-template/</c>) is resolved separately by <see cref="FindProject"/>.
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

    public Template? Find(string name) =>
        Roots
            .Select(root => (Root: root, Directory: Path.Combine(root, name)))
            .Where(x => fileSystem.DirectoryExists(x.Directory))
            .Select(x => Load(x.Directory, name, KindFor(x.Root, name)))
            .FirstOrDefault(template => template is not null);

    public Result<Template?> FindProject(string projectDirectory)
    {
        var directory = OchPaths.ProjectTemplate(projectDirectory);
        if (!fileSystem.DirectoryExists(directory))
        {
            return Result<Template?>.Ok(null);
        }

        // A project template is committed to source control, so it must never carry secrets:
        // those stay in ~/.config/och/. Refuse loudly rather than silently ignoring them.
        if (ForbiddenSecret(directory) is { } forbidden)
        {
            return Failure.Usage(
                $"project template '{directory}' contains '{forbidden}', which is not allowed: "
                + "keep keys and env files in ~/.config/och, never in och-template/");
        }

        var manifest = Path.Combine(directory, "template.json");
        if (!fileSystem.FileExists(manifest))
        {
            return Failure.Usage(
                $"project template '{directory}' has no template.json; "
                + "add one, or remove och-template/ to use a named template");
        }

        try
        {
            var parsed = JsonSerializer.Deserialize(
                fileSystem.ReadAllText(manifest), TemplateManifestJsonContext.Default.TemplateManifest);

            // A project template is standalone: never env or keys, which are user data.
            return Result<Template?>.Ok(new Template(
                Name: Template.ProjectName,
                Directory: directory,
                Dockerfile: Existing(Path.Combine(directory, "Dockerfile")),
                OpencodeConfig: Existing(Path.Combine(directory, "opencode.json")),
                KeysDirectory: null,
                EnvFile: null,
                AgentsFile: Existing(Path.Combine(directory, "AGENTS.md")),
                ShmSize: parsed?.ShmSize,
                AllowShell: parsed?.AllowShell ?? false,
                Kind: TemplateKind.Project));
        }
        catch (JsonException exception)
        {
            return Failure.Usage($"project template manifest '{manifest}' is invalid: {exception.Message}");
        }
    }

    public bool ShadowsBuiltIn(string name) =>
        IsBuiltIn(name)
        && fileSystem.FileExists(Path.Combine(paths.UserTemplates, name, "template.json"));

    public bool IsBuiltIn(string name) =>
        fileSystem.FileExists(Path.Combine(paths.Templates, name, "template.json"));

    public Result<string> CopyToUser(string name)
    {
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

        return CopyBuiltIn(name, destination);
    }

    public Result<string> CopyToProject(string name, string projectDirectory)
    {
        if (!IsBuiltIn(name))
        {
            return Failure.Usage($"'{name}' is not a built-in template (built in: {string.Join(", ", BuiltIns)})");
        }

        var destination = OchPaths.ProjectTemplate(projectDirectory);
        if (fileSystem.DirectoryExists(destination) || fileSystem.FileExists(destination))
        {
            return Failure.Usage(
                $"'{destination}' already exists; the project already defines a template");
        }

        return CopyBuiltIn(name, destination);
    }

    private Result<string> CopyBuiltIn(string name, string destination)
    {
        var source = Path.Combine(paths.Templates, name);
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

    private TemplateKind KindFor(string root, string name) =>
        root == paths.UserTemplates && fileSystem.FileExists(Path.Combine(paths.UserTemplates, name, "template.json"))
            ? TemplateKind.User
            : TemplateKind.BuiltIn;

    private Template? Load(string directory, string name, TemplateKind kind)
    {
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
            ShmSize: parsed?.ShmSize,
            AllowShell: parsed?.AllowShell ?? false,
            Kind: kind);
    }

    /// <summary>
    /// The first file or directory that would leak secrets if committed, or <c>null</c>. The
    /// user's own <c>.env</c>/<c>keys/</c> never belong in a project template; an
    /// <c>env.example</c> template is allowed because it holds no values.
    /// </summary>
    private string? ForbiddenSecret(string directory)
    {
        if (fileSystem.DirectoryExists(Path.Combine(directory, "keys")))
        {
            return "keys/";
        }

        var files = fileSystem.DirectoryExists(directory)
            ? fileSystem.EnumerateFiles(directory)
            : [];

        foreach (var file in files)
        {
            var relative = Path.GetRelativePath(directory, file);
            var name = Path.GetFileName(file);

            if (relative.Contains("secrets.env", StringComparison.Ordinal)
                || (name.StartsWith('.') && name.EndsWith(".env", StringComparison.Ordinal)))
            {
                return relative;
            }

            if (name.EndsWith(".env", StringComparison.Ordinal)
                && !name.Equals("env.example", StringComparison.Ordinal))
            {
                return relative;
            }
        }

        return null;
    }

    /// <summary>
    /// A template's env file is user data, so it lives in the config-dir template
    /// (<c>~/.config/och/templates/&lt;name&gt;/.env</c>) rather than next to a built-in.
    /// </summary>
    private string? EnvFor(string name) =>
        Existing(Path.Combine(paths.UserTemplates, name, ".env"));

    private string? Existing(string path) =>
        fileSystem.FileExists(path) || fileSystem.DirectoryExists(path) ? path : null;
}
