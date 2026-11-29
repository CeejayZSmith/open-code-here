namespace OpenCodeHere.Core.Abstractions;

public interface IFileSystem
{
    bool FileExists(string path);

    bool DirectoryExists(string path);

    void CreateDirectory(string path, UnixFileMode mode);

    string ReadAllText(string path);

    void WriteAllText(string path, string contents);

    void SetUnixFileMode(string path, UnixFileMode mode);

    /// <summary>Every file beneath <paramref name="path"/>, as absolute paths.</summary>
    IEnumerable<string> EnumerateFiles(string path);
}
