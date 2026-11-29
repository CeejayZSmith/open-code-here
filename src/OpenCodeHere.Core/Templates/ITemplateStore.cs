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
}
