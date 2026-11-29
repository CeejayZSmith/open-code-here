namespace OpenCodeHere.Core.OpenCode;

/// <summary>A host directory mounted read-only at a container path.</summary>
/// <param name="HostPath">Absolute path on the host.</param>
/// <param name="ContainerPath">Absolute path inside the container.</param>
public sealed record ReadOnlyMount(string HostPath, string ContainerPath);
