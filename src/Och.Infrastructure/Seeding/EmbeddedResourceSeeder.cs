using System.Reflection;
using System.Text;
using Och.Application.Abstractions;

namespace Och.Infrastructure.Seeding;

/// <summary>
/// Writes default config and template files embedded into the binary as resources.
/// <c>Och.Cli.csproj</c> assigns exact logical names (<c>templates/...</c> and
/// <c>secrets.example.env</c>), so this copier just mirrors them onto disk.
/// Never overwrites an existing file.
/// </summary>
public sealed class EmbeddedResourceSeeder
{
    private const string TemplatesPrefix = "templates/";
    private const string SecretsResource = "secrets.example.env";

    private readonly IFileSystem _fs;
    private readonly Assembly _assembly;

    public EmbeddedResourceSeeder(IFileSystem fs, Assembly? assembly = null)
    {
        _fs = fs;
        _assembly = assembly ?? Assembly.GetEntryAssembly() ?? typeof(EmbeddedResourceSeeder).Assembly;
    }

    /// <summary>Write all embedded templates + secrets example under the config dir.</summary>
    public SeedReport Seed(string configDirectory)
    {
        var created = new List<string>();
        var skipped = new List<string>();

        foreach (var (relative, content) in ReadEmbedded())
        {
            var target = Path.Combine(configDirectory, relative);

            // Built-in templates always track the binary: overwrite them so a newer
            // release's template fixes are delivered. Everything else (e.g. the
            // secrets example) is only created when missing.
            var overwrite = relative.StartsWith(TemplatesPrefix, StringComparison.Ordinal);

            if (_fs.FileExists(target))
            {
                if (!overwrite)
                {
                    skipped.Add(target);
                    continue;
                }

                // Rewrite only if the content actually changed, so repeat installs are quiet.
                if (_fs.ReadAllText(target) == content)
                {
                    skipped.Add(target);
                    continue;
                }
            }

            _fs.EnsureDirectory(Path.GetDirectoryName(target)!);
            _fs.WriteAllTextAtomic(target, content);
            created.Add(target);
        }

        _fs.EnsureDirectory(Path.Combine(configDirectory, "keys"));
        return new SeedReport(created, skipped);
    }

    /// <summary>Enumerate (relative path, content) for embedded templates and the secrets example.</summary>
    public IReadOnlyList<(string Path, string Content)> ReadEmbedded()
    {
        var result = new List<(string, string)>();
        foreach (var resource in _assembly.GetManifestResourceNames())
        {
            if (resource == SecretsResource || resource.StartsWith(TemplatesPrefix, StringComparison.Ordinal))
            {
                result.Add((resource, ReadResource(resource)));
            }
        }

        return result;
    }

    private string ReadResource(string resourceName)
    {
        using var stream = _assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"embedded resource not found: {resourceName}");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
