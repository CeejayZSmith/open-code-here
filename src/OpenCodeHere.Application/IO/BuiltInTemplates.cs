using System.Reflection;
using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.Application.IO;

/// <summary>
/// Installs the templates embedded in the executable into the user's data directory
/// (<c>~/.local/share/och/templates</c>) if they are not already there. Built-in templates
/// belong to the binary: <c>install.sh</c> clears that directory before running so upgrades
/// always ship the current set. User templates live under the config directory instead.
/// </summary>
public static class BuiltInTemplates
{
    private const string Prefix = "templates/";
    private const UnixFileMode DirectoryMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    public static void Install(IEnvironment environment, IFileSystem fileSystem)
    {
        var root = environment.GetVariable("XDG_DATA_HOME") is { Length: > 0 } data
            ? Path.Combine(data, "och", "templates")
            : Path.Combine(environment.GetVariable("HOME") ?? "~", ".local", "share", "och", "templates");

        if (fileSystem.DirectoryExists(root))
        {
            return;
        }

        fileSystem.CreateDirectory(root, DirectoryMode);

        foreach (var name in typeof(BuiltInTemplates).Assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            var relative = name[Prefix.Length..];
            var destination = Path.Combine(root, relative);
            fileSystem.CreateDirectory(Path.GetDirectoryName(destination)!, DirectoryMode);

            using var stream = typeof(BuiltInTemplates).Assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            fileSystem.WriteAllText(destination, reader.ReadToEnd());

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
}
