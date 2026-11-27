using System.Text.Json;
using System.Text.Json.Serialization;
using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Application.Templates;

namespace Och.Infrastructure.Io;

/// <summary>
/// Loads templates from <c>&lt;config&gt;/templates/&lt;name&gt;/template.json</c> using the
/// source-generated JSON context. Also seeds defaults (Phase 3 fills seeding in).
/// </summary>
public sealed class JsonConfigStore : IConfigStore
{
    private readonly IFileSystem _fs;
    private readonly Func<string, string?> _env;

    public JsonConfigStore(IFileSystem fs, Func<string, string?>? environment = null)
    {
        _fs = fs;
        _env = environment ?? Environment.GetEnvironmentVariable;
    }

    public string OpenCodeConfigPath => Path.Combine(_fs.ConfigDirectory, "opencode.json");
    public string SecretsEnvPath => Path.Combine(_fs.ConfigDirectory, "secrets.env");
    public string KeysDirectory => Path.Combine(_fs.ConfigDirectory, "keys");
    public string TemplatesDirectory => Path.Combine(_fs.ConfigDirectory, "templates");

    public Result<Template> LoadTemplate(string name)
    {
        var folder = Path.Combine(TemplatesDirectory, name);
        var file = Path.Combine(folder, "template.json");
        if (!_fs.FileExists(file))
        {
            return Result<Template>.Fail(
                $"template '{name}' not found at {folder} (run 'och install' to seed defaults).",
                FailureKind.Usage);
        }

        try
        {
            var json = _fs.ReadAllText(file);
            var template = JsonSerializer.Deserialize(json, OchJsonContext.Default.Template);
            if (template is null)
            {
                return Result<Template>.Fail($"template '{name}' is empty or invalid.", FailureKind.Usage);
            }

            return Result<Template>.Ok(Normalize(template, name, folder));
        }
        catch (JsonException ex)
        {
            return Result<Template>.Fail($"template '{name}' is invalid JSON: {ex.Message}", FailureKind.Usage);
        }
    }

    private static Template Normalize(Template template, string name, string folder) => template with
    {
        Name = template.Name ?? name,
        FolderPath = folder,
        Mounts = template.Mounts ?? [],
        Volumes = template.Volumes ?? [],
        Env = template.Env ?? [],
        Setup = template.Setup ?? [],
    };

    public Result<SeedReport> SeedDefaults(bool onlyIfMissing = true)
    {
        var created = new List<string>();
        var skipped = new List<string>();

        _fs.EnsureDirectory(TemplatesDirectory);

        void EnsureFile(string path, string content)
        {
            if (_fs.FileExists(path) && onlyIfMissing)
            {
                skipped.Add(path);
                return;
            }

            _fs.WriteAllTextAtomic(path, content);
            created.Add(path);
        }

        EnsureFile(OpenCodeConfigPath, "{}\n");
        EnsureFile(Path.Combine(_fs.ConfigDirectory, "secrets.example.env"), "# see README\n");

        return Result<SeedReport>.Ok(new SeedReport(created, skipped));
    }
}
