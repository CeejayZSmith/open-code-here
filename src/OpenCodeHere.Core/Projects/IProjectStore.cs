using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Core.Projects;

/// <summary>Owns a project's <c>.och/</c> directory and its <c>config.json</c>.</summary>
public interface IProjectStore
{
    /// <summary>Whether <paramref name="projectDirectory"/> has been initialized with <c>och init</c>.</summary>
    bool Exists(string projectDirectory);

    /// <summary>Creates <c>.och/</c> and <c>config.json</c>. Does nothing if already initialized.</summary>
    Result<Project> Init(string projectDirectory);

    /// <summary>Loads an initialized project, or fails with <see cref="FailureKind.NotInitialized"/>.</summary>
    Result<Project> Open(string projectDirectory);

    /// <summary>Records the project's template in <c>config.json</c>.</summary>
    Result<bool> SaveTemplate(Project project, string? templateName);

    /// <summary>Records the project's read-only additional directories in <c>config.json</c>.</summary>
    Result<bool> SaveAdditionalDirectories(Project project, IReadOnlyList<string> directories);
}
