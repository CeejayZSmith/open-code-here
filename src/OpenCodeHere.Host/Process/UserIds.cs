using System.Runtime.InteropServices;

namespace OpenCodeHere.Host.Process;

/// <summary>Reads the host UID/GID from libc.</summary>
public static partial class UserIds
{
    public static int Uid => (int)getuid();

    public static int Gid => (int)getgid();

    [LibraryImport("libc")]
    private static partial uint getuid();

    [LibraryImport("libc")]
    private static partial uint getgid();
}
