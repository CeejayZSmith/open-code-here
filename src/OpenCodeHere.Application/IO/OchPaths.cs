using OpenCodeHere.Core.Abstractions;

namespace OpenCodeHere.Application.IO;

/// <summary>
/// The XDG base directories <c>och</c> uses. Data (installed templates, the binary) lives
/// under <c>$XDG_DATA_HOME</c>; user-editable config (opencode.json, keys, env files) lives
/// under <c>$XDG_CONFIG_HOME</c>.
/// </summary>
public sealed class OchPaths(IEnvironment environment)
{
    public string Data => Path.Combine(Base("XDG_DATA_HOME", ".local", "share"), "och");

    public string Config => Path.Combine(Base("XDG_CONFIG_HOME", ".config"), "och");

    public string Templates => Path.Combine(Data, "templates");

    public string UserTemplates => Path.Combine(Config, "templates");

    /// <summary>The single project-defined template directory, committed with the project.</summary>
    public static string ProjectTemplate(string projectDirectory) =>
        Path.Combine(projectDirectory, "och-template");

    private string Base(string variable, params string[] fallback) =>
        environment.GetVariable(variable) is { Length: > 0 } xdg
            ? xdg
            : Path.Combine([environment.GetVariable("HOME") ?? "~", .. fallback]);
}
