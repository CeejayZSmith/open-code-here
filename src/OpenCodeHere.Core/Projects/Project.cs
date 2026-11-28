namespace OpenCodeHere.Core.Projects;

/// <summary>A project, loaded from its <c>.och/</c> directory.</summary>
/// <param name="Directory">The resolved project directory.</param>
/// <param name="Config">The parsed <c>config.json</c>.</param>
public sealed record Project(string Directory, ProjectConfig Config)
{
    public string ContainerName => ProjectId.ContainerName(Config.ProjectId);

    public string VolumeName => ProjectId.VolumeName(Config.ProjectId);
}
