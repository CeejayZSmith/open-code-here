using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.Application.IO;

public sealed class PhysicalFileSystem : IFileSystem
{
    public bool FileExists(string path) => File.Exists(path);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public void CreateDirectory(string path, UnixFileMode mode)
    {
        Directory.CreateDirectory(path);

        // Respect the requested mode even when umask or an existing dir would differ.
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, mode);
        }
    }

    public string ReadAllText(string path) => File.ReadAllText(path);

    public void WriteAllText(string path, string contents) => File.WriteAllText(path, contents);

    public void SetUnixFileMode(string path, UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, mode);
        }
    }

    public IEnumerable<string> EnumerateFiles(string path) => Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories);
}
