namespace OpenCodeHere.Core.Templates;

/// <summary>Where a template was resolved from, which determines how the project uses it.</summary>
public enum TemplateKind
{
    /// <summary>A template shipped inside the <c>och</c> binary, installed into the data dir.</summary>
    BuiltIn,

    /// <summary>A template the user authored under <c>~/.config/och/templates/</c>.</summary>
    User,

    /// <summary>
    /// The single template committed in the project itself, under <c>&lt;project&gt;/och-template/</c>.
    /// It is standalone: when present it is the project's template and named templates are refused.
    /// </summary>
    Project,
}
