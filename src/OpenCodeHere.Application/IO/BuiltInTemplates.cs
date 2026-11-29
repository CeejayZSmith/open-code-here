using System.Reflection;
using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.Application.IO;

/// <summary>
/// Installs the templates embedded in the executable into the data directory if they are not
/// already there. Built-in templates belong to the binary: <c>install.sh</c> clears that
/// directory before running so upgrades always ship the current set. User templates live
/// under the config directory instead.
/// </summary>
public static class BuiltInTemplates
{
    private const string Prefix = "templates/";
    private const string EnvExample = "env.example";
    private const UnixFileMode DirectoryMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    public static void Install(OchPaths paths, IFileSystem fileSystem)
    {
        // Only extract a built-in tree that is not already there (install.sh clears it on
        // upgrade). env.example is offered separately, since the user's .env is their file.
        if (!fileSystem.DirectoryExists(paths.Templates))
        {
            fileSystem.CreateDirectory(paths.Templates, DirectoryMode);

            foreach (var name in typeof(BuiltInTemplates).Assembly.GetManifestResourceNames()
                         .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)))
            {
                var relative = name[Prefix.Length..];
                var destination = Path.Combine(paths.Templates, relative);
                fileSystem.CreateDirectory(Path.GetDirectoryName(destination)!, DirectoryMode);
                fileSystem.WriteAllText(destination, Read(name));

                // Scripts shipped with a template must stay executable in the copy.
                if (destination.EndsWith(".sh", StringComparison.Ordinal))
                {
                    fileSystem.SetUnixFileMode(destination,
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                        | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                }
            }
        }

        OfferEnvExamples(paths, fileSystem);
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
