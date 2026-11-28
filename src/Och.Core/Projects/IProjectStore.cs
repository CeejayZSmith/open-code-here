using Och.Core.Results;

namespace Och.Core.Projects;

/// <summary>Loads, creates, and saves a project's <c>.och/</c> directory and its files.</summary>
public interface IProjectStore
{
    /// <summary>Creates <c>.och/</c> and <c>config.json</c> if missing, then returns the loaded project.</summary>
    Result<Project> Open(string projectDirectory);

    /// <summary>Persists <c>state.json</c>.</summary>
    Result<bool> SaveState(Project project, ProjectState state);
}
