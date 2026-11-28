namespace OpenCodeHere.Core.Projects;

/// <summary>Naming scheme derived from a project's random id.</summary>
public static class ProjectId
{
    public static string New() => Guid.NewGuid().ToString();

    public static string ContainerName(string projectId) => $"och-{projectId}";

    public static string VolumeName(string projectId) => $"och-{projectId}-data";
}
