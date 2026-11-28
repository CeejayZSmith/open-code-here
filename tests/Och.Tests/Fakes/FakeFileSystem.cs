using Och.Application.Abstractions;

namespace Och.Tests.Fakes;

/// <summary>In-memory IFileSystem for tests. Directories/files are tracked as sets.</summary>
public sealed class FakeFileSystem : IFileSystem
{
    private readonly HashSet<string> _files = new(StringComparer.Ordinal);
    private readonly HashSet<string> _dirs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _contents = new(StringComparer.Ordinal);

    public FakeFileSystem(string home = "/home/test", string config = "/home/test/.config/och", string? data = null)
    {
        HomeDirectory = home;
        ConfigDirectory = config;
        DataDirectory = data ?? Path.Combine(home, ".local", "share");
        _dirs.Add(home);
        _dirs.Add(config);
    }

    public string HomeDirectory { get; }
    public string ConfigDirectory { get; }
    public string DataDirectory { get; }

    public string ExpandHome(string path) =>
        path == "~" ? HomeDirectory
        : path.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(HomeDirectory, path[2..])
        : path;

    public bool DirectoryExists(string path) => _dirs.Contains(path);
    public bool FileExists(string path) => _files.Contains(path);

    public void AddDirectory(string path) => _dirs.Add(path);
    public void AddFile(string path, string content = "") { _files.Add(path); _contents[path] = content; }

    public void CreateDirectory(string path) { _dirs.Add(path); }
    public string ReadAllText(string path) => _contents[path];
    public void WriteAllText(string path, string content) { _files.Add(path); _contents[path] = content; }
    public void WriteAllTextAtomic(string path, string content) => WriteAllText(path, content);
    public void EnsureDirectory(string path) => _dirs.Add(path);    public void SetMode(string path, UnixFileMode mode) { }
    public void Delete(string path) { _files.Remove(path); _dirs.Remove(path); }
    public IEnumerable<string> EnumerateDirectories(string path) =>
        _dirs.Where(d => Path.GetDirectoryName(d) == path);

    public IEnumerable<string> EnumerateFiles(string path) =>
        _files.Where(f => Path.GetDirectoryName(f) == path);
}

/// <summary>In-memory IConfigStore exposing configurable paths.</summary>
public sealed class FakeConfigStore : IConfigStore
{
    private readonly FakeFileSystem _fs;

    public FakeConfigStore(FakeFileSystem fs) => _fs = fs;

    public string OpenCodeConfigPath => Path.Combine(_fs.ConfigDirectory, "opencode.json");
    public string SecretsEnvPath => Path.Combine(_fs.ConfigDirectory, "secrets.env");
    public string KeysDirectory => Path.Combine(_fs.ConfigDirectory, "keys");
    public string TemplatesDirectory => Path.Combine(_fs.ConfigDirectory, "templates");

    public Och.Application.Results.Result<Och.Application.Models.Template> LoadTemplate(string name) =>
        throw new NotSupportedException();

    public Och.Application.Results.Result<SeedReport> SeedDefaults(bool onlyIfMissing = true) =>
        throw new NotSupportedException();
}
