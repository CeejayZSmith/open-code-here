using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Core.Projects;

/// <summary>Loads and creates a project's <c>.och/</c> directory and its <c>config.json</c>.</summary>
public interface IProjectStore
{
    /// <summary>Creates <c>.och/</c> and <c>config.json</c> if missing, then returns the loaded project.</summary>
    Result<Project> Open(string projectDirectory);
}
