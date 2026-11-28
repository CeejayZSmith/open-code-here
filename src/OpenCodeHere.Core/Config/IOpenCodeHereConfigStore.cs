namespace OpenCodeHere.Core.Config;

/// <summary>Resolved user inputs mounted into the container.</summary>
/// <param name="OpencodeConfigPath">Mounted read-only if it exists.</param>
/// <param name="KeysDirectory">Mounted read-only if it exists.</param>
/// <param name="SecretsEnvPath">Passed via <c>--env-file</c> if it exists.</param>
public sealed record SecretInputs(string? OpencodeConfigPath, string? KeysDirectory, string? SecretsEnvPath);

/// <summary>Paths and bootstrap of <c>~/.config/och</c>.</summary>
public interface IOpenCodeHereConfigStore
{
    /// <summary>Creates any missing defaults and returns what should be mounted.</summary>
    SecretInputs Ensure();
}
