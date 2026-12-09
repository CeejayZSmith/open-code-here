using System.Reflection;
using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.Application.IO;

/// <summary>
/// Installs the templates embedded in the executable into the data directory. Built-in templates
/// belong to the binary: that directory is regenerated whenever the embedded set differs from what
/// is on disk, so upgrading the binary ships the current templates even when it is replaced
/// without <c>install.sh</c>. User templates live under the config directory and are never touched.
/// </summary>
public static class BuiltInTemplates
{
    private const string Prefix = "templates/";
    private const string EnvExample = "env.example";
    private const UnixFileMode DirectoryMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const UnixFileMode ScriptMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
        | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    public static void Install(OchPaths paths, IFileSystem fileSystem)
    {
        var embedded = typeof(BuiltInTemplates).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal) && !name.EndsWith(EnvExample, StringComparison.Ordinal))
            .ToList();

        // Regenerate only when the binary's templates differ from disk. Without this, replacing the
        // binary (rather than running install.sh, which clears the directory) would keep stale
        // templates forever, and a template change would never reach an existing install.
        if (NeedsInstall(paths, fileSystem, embedded))
        {
            fileSystem.CreateDirectory(paths.Templates, DirectoryMode);

            foreach (var name in embedded)
            {
                var destination = Path.Combine(paths.Templates, name[Prefix.Length..]);
                fileSystem.CreateDirectory(Path.GetDirectoryName(destination)!, DirectoryMode);
                fileSystem.WriteAllText(destination, Read(name));

                // Scripts shipped with a template must stay executable in the copy.
                if (destination.EndsWith(".sh", StringComparison.Ordinal))
                {
                    fileSystem.SetUnixFileMode(destination, ScriptMode);
                }
            }
        }

        OfferEnvExamples(paths, fileSystem);
    }

    /// <summary>
    /// True when the on-disk templates do not match the embedded ones: a file is missing, or its
    /// contents differ (which is how a binary upgrade introduces new template files and settings).
    /// </summary>
    private static bool NeedsInstall(OchPaths paths, IFileSystem fileSystem, IEnumerable<string> embedded)
    {
        if (!fileSystem.DirectoryExists(paths.Templates))
        {
            return true;
        }

        foreach (var name in embedded)
        {
            var path = Path.Combine(paths.Templates, name[Prefix.Length..]);
            if (!fileSystem.FileExists(path) || fileSystem.ReadAllText(path) != Read(name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Copies each built-in template's <c>env.example</c> to
    /// <c>~/.config/och/templates/&lt;name&gt;/.env</c> when the user has no env file yet.
    /// Never overwrites: that file belongs to the user.
    /// </summary>
    private static void OfferEnvExamples(OchPaths paths, IFileSystem fileSystem)
    {
        foreach (var name in typeof(BuiltInTemplates).Assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal) && n.EndsWith(EnvExample, StringComparison.Ordinal)))
        {
            var template = name[Prefix.Length..^EnvExample.Length].TrimEnd('/');
            if (template.Length == 0)
            {
                continue;
            }

            var directory = Path.Combine(paths.UserTemplates, template);
            if (fileSystem.FileExists(Path.Combine(directory, ".env")))
            {
                continue;
            }

            fileSystem.CreateDirectory(directory, DirectoryMode);
            fileSystem.WriteAllText(Path.Combine(directory, ".env"), Read(name));
        }
    }

    private static string Read(string resource)
    {
        using var stream = typeof(BuiltInTemplates).Assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
