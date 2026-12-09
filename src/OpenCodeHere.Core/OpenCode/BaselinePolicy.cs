namespace OpenCodeHere.Core.OpenCode;

/// <summary>
/// The opencode 2 permission baseline <c>och</c> installs as the container's system
/// config (<c>/etc/opencode/opencode.json</c>). It restores the isolation the stock
/// opencode 2 image gives up: the project directory stays read/write, read-only
/// additional directories are readable but never editable, and everything else asks.
/// </summary>
/// <remarks>
/// This is a default, not a hard guarantee. Permission rules are an ordered,
/// last-match-wins array merged across config files, so a user or project template that
/// supplies its own <c>opencode.json</c> can relax these rules to avoid prompts.
/// </remarks>
public static class BaselinePolicy
{
    /// <summary>Where opencode 2 reads system-wide configuration.</summary>
    public const string ContainerPath = "/etc/opencode/opencode.json";

    /// <summary>
    /// The JSON written to <see cref="ContainerPath"/>. When <paramref name="allowShell"/> is
    /// set (stack templates that drive dotnet/unity/npm/uv/git) shell runs without prompting;
    /// otherwise it asks, matching opencode 1's default.
    /// </summary>
    public static string Json(bool allowShell) =>
        $$"""
        {
          "$schema": "https://opencode.ai/config.json",
          "permissions": [
            { "action": "external_directory", "resource": "*", "effect": "ask" },
            { "action": "external_directory", "resource": "{{OpenCodeRun.AdditionalDirectoryRoot}}/*", "effect": "allow" },
            { "action": "read", "resource": "{{OpenCodeRun.AdditionalDirectoryRoot}}/*", "effect": "allow" },
            { "action": "edit", "resource": "{{OpenCodeRun.AdditionalDirectoryRoot}}/*", "effect": "deny" },
            { "action": "shell", "resource": "*", "effect": "{{(allowShell ? "allow" : "ask")}}" }
          ]
        }
        """;
}
