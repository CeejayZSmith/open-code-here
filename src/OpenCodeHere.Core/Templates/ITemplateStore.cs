using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Core.Templates;

/// <summary>Resolves built-in templates from the user's data and config directories.</summary>
public interface ITemplateStore
{
    /// <summary>Named template names available to the user (built-in and user templates).</summary>
    IReadOnlyList<string> Available { get; }

    /// <summary>Loads a named template; <c>null</c> when no such template exists.</summary>
    Template? Find(string name);

    /// <summary>
    /// Loads the single project-defined template from <c>&lt;projectDirectory&gt;/och-template/</c>,
    /// or <c>Ok(null)</c> when the project does not define one. Fails loudly when the directory
    /// holds secrets (<c>keys/</c>, <c>.env</c>, <c>*.env</c>) or a malformed manifest.
    /// </summary>
    Result<Template?> FindProject(string projectDirectory);

    /// <summary>
    /// True when a user template shadows a built-in of the same name, so the user knows the
    /// template they get is their own copy rather than the shipped one.
    /// </summary>
    bool ShadowsBuiltIn(string name);

    /// <summary>Whether <paramref name="name"/> is a shipped built-in template.</summary>
    bool IsBuiltIn(string name);

    /// <summary>
    /// Copies a built-in template into the user template directory so it can be edited.
    /// Succeeds with the destination directory, or fails when the name is not a built-in or
    /// the user copy already exists.
    /// </summary>
    Result<string> CopyToUser(string name);

    /// <summary>
    /// Copies a built-in template into <c>&lt;projectDirectory&gt;/och-template/</c> so it can be
    /// committed and edited with the project. Fails when the name is not a built-in or the
    /// project already defines a template.
    /// </summary>
    Result<string> CopyToProject(string name, string projectDirectory);
}
