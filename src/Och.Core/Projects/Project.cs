namespace Och.Core.Projects;

/// <summary>A project's local state, loaded from its <c>.och/</c> directory.</summary>
/// <param name="Directory">The resolved project directory.</param>
/// <param name="Config">The parsed <c>config.json</c>.</param>
/// <param name="State">The parsed <c>state.json</c>.</param>
public sealed record Project(string Directory, ProjectConfig Config, ProjectState State)
{
    public string ContainerName => ProjectId.ContainerName(Config.ProjectId);

    public string VolumeName => ProjectId.VolumeName(Config.ProjectId);
}
