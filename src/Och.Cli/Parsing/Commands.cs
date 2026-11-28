using System.Diagnostics.CodeAnalysis;

namespace Och.Cli.Parsing;

/// <summary>Parsed command records. One per supported subcommand.</summary>
public abstract record Command
{
    public sealed record Run(
        string Directory,
        IReadOnlyList<string> ExtraDirectories,
        string Template,
        string? SessionId,
        bool NewSession,
        bool Fresh,
        bool NoPull,
        bool DryRun) : Command;

    public sealed record Install(string? Prefix, bool ModifyPath) : Command;

    public sealed record Uninstall(bool Yes, bool Volumes, bool Purge, string? Directory = null) : Command;

    public sealed record Config(ConfigTarget Target, string? Argument) : Command;

    public sealed record Forget(string Directory) : Command;

    public sealed record Doctor(string Directory, string? Template = null) : Command;

    public sealed record Version : Command;

    public sealed record Help : Command;

    /// <summary>Printed when argv is invalid; carries the message and usage exit code.</summary>
    public sealed record Invalid(string Message) : Command;
}

public enum ConfigTarget
{
    /// <summary>Edit opencode.json.</summary>
    Config,

    /// <summary>List or open template folder(s).</summary>
    Templates,

    /// <summary>Open a specific file.</summary>
    File,
}
