using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.Application.IO;

public sealed class HostEnvironment : IEnvironment
{
    public string CurrentDirectory => Directory.GetCurrentDirectory();

    public string? GetVariable(string name) => Environment.GetEnvironmentVariable(name);

    public int Uid => Process.UserIds.Uid;

    public int Gid => Process.UserIds.Gid;
}
