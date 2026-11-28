using System.Runtime.Versioning;
using Och.Application.Abstractions;

namespace Och.Infrastructure.Io;

/// <summary>
/// Real filesystem adapter. Resolves XDG paths, expands <c>~</c>, performs atomic
/// writes (temp + rename) and chmod. All I/O is confined here.
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class PhysicalFileSystem : IFileSystem
{
    public PhysicalFileSystem()
    {
        HomeDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(HomeDirectory))
        {
            HomeDirectory = Environment.GetEnvironmentVariable("HOME") ?? Directory.GetCurrentDirectory();
        }

        var xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        ConfigDirectory = string.IsNullOrEmpty(xdg)
            ? Path.Combine(HomeDirectory, ".config", "och")
            : Path.Combine(xdg, "och");

        var data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        DataDirectory = string.IsNullOrEmpty(data)
            ? Path.Combine(HomeDirectory, ".local", "share")
            : data;
    }

    public string HomeDirectory { get; }

    public string ConfigDirectory { get; }

    public string DataDirectory { get; }

    public string ExpandHome(string path)
    {
        if (path == "~")
        {
            return HomeDirectory;
        }

        if (path.StartsWith("~/", StringComparison.Ordinal))
        {
            return Path.Combine(HomeDirectory, path[2..]);
        }

        return path;
    }

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public bool FileExists(string path) => File.Exists(path);

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public string ReadAllText(string path) => File.ReadAllText(path);

    public void WriteAllText(string path, string content) => File.WriteAllText(path, content);

    public void WriteAllTextAtomic(string path, string content)
    {
        var dir = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(dir);
        var temp = Path.Combine(dir, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        File.WriteAllText(temp, content);
        File.Move(temp, path, overwrite: true);
    }
    public void EnsureDirectory(string path) => Directory.CreateDirectory(path);

    public void SetMode(string path, UnixFileMode mode) => File.SetUnixFileMode(path, mode);

    public void Delete(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
        else if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public IEnumerable<string> EnumerateDirectories(string path) =>
        Directory.Exists(path) ? Directory.EnumerateDirectories(path) : [];

    public IEnumerable<string> EnumerateFiles(string path) =>
        Directory.Exists(path) ? Directory.EnumerateFiles(path) : [];
}
