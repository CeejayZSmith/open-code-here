namespace OpenCodeHere.Core.Templates;

/// <summary>Resolves built-in templates from the user's data and config directories.</summary>
public interface ITemplateStore
{
    /// <summary>Template names available to the user.</summary>
    IReadOnlyList<string> Available { get; }

    /// <summary>Loads a template by name; <c>null</c> when no such template exists.</summary>
    Template? Find(string name);
}
