using System.Runtime.InteropServices;

namespace Och.Infrastructure.Process;

/// <summary>Reads the invoking process's uid/gid so files inside the container aren't root-owned.</summary>
public static partial class UserIds
{
    [LibraryImport("libc", EntryPoint = "getuid")]
    private static partial uint GetUid();

    [LibraryImport("libc", EntryPoint = "getgid")]
    private static partial uint GetGid();

    public static int Uid => (int)GetUid();

    public static int Gid => (int)GetGid();
}
