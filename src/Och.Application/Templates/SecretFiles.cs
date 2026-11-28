namespace Och.Application.Templates;

/// <summary>
/// Well-known secret-looking files. The agent can read anything in a mounted tree, so a
/// <c>.env</c> or a private key in a shared folder is a leak - reported as a warning.
/// </summary>
public static class SecretFiles
{
    private static readonly string[] ExactNames =
    [
        ".env",
        "secrets.env",
        ".npmrc",
        ".pypirc",
        ".netrc",
        "id_rsa",
        "id_dsa",
        "id_ecdsa",
        "id_ed25519",
    ];

    private static readonly string[] Extensions = [".env", ".pem", ".key", ".p12", ".pfx"];

    /// <summary>
    /// Top-level secret-looking files in <paramref name="directory"/> (globs such as
    /// <c>*.pem</c> and <c>.env.*</c> are matched like an excludes list).
    /// </summary>
    public static IReadOnlyList<string> Find(IEnumerable<string> paths) =>
        paths.Where(IsSecret).OrderBy(p => p, StringComparer.Ordinal).ToList();

    public static bool IsSecret(string path)
    {
        var name = Path.GetFileName(path);
        if (name.Length == 0)
        {
            return false;
        }

        if (ExactNames.Contains(name, StringComparer.Ordinal))
        {
            return true;
        }

        // .env.local, .env.production, ...
        if (name.StartsWith(".env.", StringComparison.Ordinal))
        {
            return true;
        }

        var ext = Path.GetExtension(name);
        return Extensions.Contains(ext, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Directory globs that exclude the known secret files (for <c>.gitignore</c>).</summary>
    public const string IgnoreGlobs = ".env\n.env.*\n*.env\n*.pem\n*.key\n*.p12\n*.pfx\n";
}
