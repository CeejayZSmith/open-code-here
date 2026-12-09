using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.Application.IO;

/// <summary>Bootstraps the config directory and reports what exists to mount.</summary>
public sealed class JsonConfigStore(OchPaths paths, IFileSystem fileSystem) : IOpenCodeHereConfigStore
{
    private const UnixFileMode KeysMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private const string SecretsExample = """
        # Optional environment variables passed to the opencode container.
        # Copy to secrets.env and fill in. Values are visible to `docker inspect`.
        #
        # Prefer ~/.config/och/keys/* instead and reference them from opencode.json:
        #   { "providers": { "anthropic": { "settings": { "apiKey": "{file:/run/och/keys/anthropic}" } } } }
        """;

    public SecretInputs Ensure(bool allowShell) => Ensure(allowShell, templateConfig: null);

    public SecretInputs Ensure(bool allowShell, string? templateConfig)
    {
        var root = paths.Config;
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

        var baseline = WriteBaseline(root, allowShell);

        // The user's opencode.json is mounted read-only and untouched; a template contributes
        // through the system config instead, which opencode merges underneath the user's.
        return new SecretInputs(
            OpencodeConfigPath: Existing(Path.Combine(root, "opencode.json")),
            KeysDirectory: Existing(keys),
            SecretsEnvPath: Existing(Path.Combine(root, "secrets.env")),
            BaselineConfigPath: templateConfig is null
                ? baseline
                : WriteTemplateBaseline(root, templateConfig, baseline),
            AllowShell: allowShell);
    }

    /// <summary>
    /// Writes the file mounted as the container's system config (<c>/etc/opencode/opencode.json</c>):
    /// och's permission baseline with a template's <c>opencode.json</c> merged in. opencode merges
    /// system config *under* the user's config, so a template can only supply defaults the user
    /// has not set. A built-in template shipping the DSML recovery plugin therefore cannot hide
    /// the providers, model or keys the user configured in <c>~/.config/och/opencode.json</c>.
    /// </summary>
    private string WriteTemplateBaseline(string root, string templateConfig, string baseline)
    {
        var baselineNode = JsonNode.Parse(fileSystem.ReadAllText(baseline))!.AsObject();
        var merged = (JsonObject)baselineNode.DeepClone();
        var template = JsonNode.Parse(fileSystem.ReadAllText(templateConfig))!.AsObject();

        // A template must not supply permission rules: those always come from och's baseline, so a
        // template cannot relax the isolation it was given. (allowShell controls shell instead.)
        template.Remove("permissions");

        JsonMerge.DeepMerge(merged, template);

        var directory = Path.Combine(root, "templates");
        if (!fileSystem.DirectoryExists(directory))
        {
            fileSystem.CreateDirectory(directory, KeysMode);
        }

        var path = Path.Combine(directory, "opencode.json");
        fileSystem.WriteAllText(path, merged.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        return path;
    }

    /// <summary>
    /// Writes the permission baseline mounted as the container's system config. Rewritten on
    /// every run so a template switch (which changes whether shell is allowed) takes effect.
    /// </summary>
    private string WriteBaseline(string root, bool allowShell)
    {
        var directory = Path.Combine(root, "baseline");
        if (!fileSystem.DirectoryExists(directory))
        {
            fileSystem.CreateDirectory(directory, KeysMode);
        }

        var path = Path.Combine(directory, "opencode.json");
        fileSystem.WriteAllText(path, BaselinePolicy.Json(allowShell) + "\n");
        return path;
    }

    private string? Existing(string path) =>
        fileSystem.FileExists(path) || fileSystem.DirectoryExists(path) ? path : null;
}
