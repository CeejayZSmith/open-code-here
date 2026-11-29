using OpenCodeHere.Core.Results;

namespace OpenCodeHere.Core.Templates;

/// <summary>Resolves built-in templates from the user's data and config directories.</summary>
public interface ITemplateStore
{
    /// <summary>Template names available to the user.</summary>
    IReadOnlyList<string> Available { get; }

    /// <summary>Loads a template by name; <c>null</c> when no such template exists.</summary>
    Template? Find(string name);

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
}
