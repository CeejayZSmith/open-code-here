using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.Tests;

/// <summary>An <see cref="ICliWriter"/> that records stdout and stderr separately.</summary>
internal sealed class TestCliWriter : ICliWriter
{
    public StringWriter Out { get; } = new();

    public StringWriter Err { get; } = new();

    public void WriteLine(string text) => Out.WriteLine(text);

    public void WriteError(string text) => Err.WriteLine(text);

    public string All => Out.ToString() + Err;

    public override string ToString() => $"OUT:\n{Out}\nERR:\n{Err}";
}

internal sealed class FakeFileSystem : IFileSystem
{
    public HashSet<string> Files { get; } = new(StringComparer.Ordinal);

    public HashSet<string> Directories { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, UnixFileMode> Modes { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> Contents { get; } = new(StringComparer.Ordinal);

    public bool FileExists(string path) => Files.Contains(path);

    public bool DirectoryExists(string path) => Directories.Contains(path);

    public void CreateDirectory(string path, UnixFileMode mode)
    {
        Directories.Add(path);
        Modes[path] = mode;
    }

    public string ReadAllText(string path) => Contents[path];

    public void WriteAllText(string path, string contents)
    {
        Files.Add(path);
        Contents[path] = contents;
    }

    public void SetUnixFileMode(string path, UnixFileMode mode) => Modes[path] = mode;
}

internal sealed class FakeEnvironment : IEnvironment
{
    public string CurrentDirectory { get; set; } = "/project";

    public Dictionary<string, string> Variables { get; } = new(StringComparer.Ordinal);

    public int Uid => 1000;

    public int Gid => 1000;

    public string? GetVariable(string name) => Variables.GetValueOrDefault(name);
}
