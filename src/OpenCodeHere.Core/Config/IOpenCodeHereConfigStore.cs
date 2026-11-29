namespace OpenCodeHere.Core.Config;

/// <summary>Resolved user inputs mounted into the container.</summary>
/// <param name="OpencodeConfigPath">Mounted read-only if it exists.</param>
/// <param name="KeysDirectory">Mounted read-only if it exists.</param>
/// <param name="SecretsEnvPath">Passed via <c>--env-file</c> if it exists.</param>
/// <param name="BaselineConfigPath">Mounted read-only as the container's system config.</param>
/// <param name="AllowShell">Whether the baseline lets shell run without prompting.</param>
public sealed record SecretInputs(
    string? OpencodeConfigPath,
    string? KeysDirectory,
    string? SecretsEnvPath,
    string? BaselineConfigPath = null,
    bool AllowShell = false);

/// <summary>Paths and bootstrap of <c>~/.config/och</c>.</summary>
public interface IOpenCodeHereConfigStore
{
    /// <summary>Creates any missing defaults and returns what should be mounted.</summary>
    /// <param name="allowShell">Whether the permission baseline lets shell run without prompting.</param>
    SecretInputs Ensure(bool allowShell);
}
