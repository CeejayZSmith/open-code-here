using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;

namespace OpenCodeHere.Application.IO;

/// <summary>Bootstraps <c>~/.config/och</c> and reports what exists to mount.</summary>
public sealed class JsonConfigStore(IEnvironment environment, IFileSystem fileSystem) : IOpenCodeHereConfigStore
{
    private const UnixFileMode KeysMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private const string SecretsExample = """
        # Optional environment variables passed to the opencode container.
        # Copy to secrets.env and fill in. Values are visible to `docker inspect`.
        #
        # Prefer ~/.config/och/keys/* instead and reference them from opencode.json:
        #   { "provider": { "anthropic": { "options": { "apiKey": "{file:/run/och/keys/anthropic}" } } } }
        """;

    public SecretInputs Ensure()
    {
        var root = Root;
        if (!fileSystem.DirectoryExists(root))
        {
            fileSystem.CreateDirectory(root, KeysMode);
            fileSystem.WriteAllText(Path.Combine(root, "opencode.json"), "{}\n");
            fileSystem.WriteAllText(Path.Combine(root, "secrets.example.env"), SecretsExample + "\n");
        }

        var keys = Path.Combine(root, "keys");
        if (!fileSystem.DirectoryExists(keys))
        {
            fileSystem.CreateDirectory(keys, KeysMode);
        }

        return new SecretInputs(
            OpencodeConfigPath: Existing(Path.Combine(root, "opencode.json")),
            KeysDirectory: Existing(keys),
            SecretsEnvPath: Existing(Path.Combine(root, "secrets.env")));
    }

    private string Root =>
        environment.GetVariable("XDG_CONFIG_HOME") is { Length: > 0 } configHome
            ? Path.Combine(configHome, "och")
            : Path.Combine(environment.GetVariable("HOME") ?? "~", ".config", "och");

    private string? Existing(string path) =>
        fileSystem.FileExists(path) || fileSystem.DirectoryExists(path) ? path : null;
}
