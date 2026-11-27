using Och.Application.Abstractions;
using Och.Application.Models;
using Och.Application.Results;
using Och.Tests.Fakes;

namespace Och.Tests.Fakes;

/// <summary>Config store returning a fixed template and controllable paths.</summary>
public sealed class StubConfigStore : IConfigStore
{
    private readonly FakeFileSystem _fs;

    public StubConfigStore(FakeFileSystem fs, Template? template = null)
    {
        _fs = fs;
        Template = template ?? new Template
        {
            Name = "full",
            Image = new TemplateImage { Base = "ghcr.io/anomalyco/opencode:latest" },
            Mounts = [new TemplateMount { Source = "${PROJECT}", Target = "/workspace/main" }],
        };
    }

    public Template Template { get; }

    public string OpenCodeConfigPath => Path.Combine(_fs.ConfigDirectory, "opencode.json");
    public string SecretsEnvPath => Path.Combine(_fs.ConfigDirectory, "secrets.env");
    public string KeysDirectory => Path.Combine(_fs.ConfigDirectory, "keys");
    public string TemplatesDirectory => Path.Combine(_fs.ConfigDirectory, "templates");

    public Result<Template> LoadTemplate(string name) =>
        name == Template.Name
            ? Result<Template>.Ok(Template)
            : Result<Template>.Fail($"template '{name}' not found", FailureKind.Usage);

    public Result<SeedReport> SeedDefaults(bool onlyIfMissing = true) =>
        Result<SeedReport>.Ok(new SeedReport([], []));
}

/// <summary>In-memory state store.</summary>
public sealed class FakeStateStore : IStateStore
{
    private readonly Dictionary<string, ProjectState> _states = new();

    public void Set(string projectDir, ProjectState state) => _states[projectDir] = state;

    public Result<ProjectState?> Load(string projectDir) =>
        Result<ProjectState?>.Ok(_states.GetValueOrDefault(projectDir));

    public Result<Unit> Save(string projectDir, ProjectState state)
    {
        _states[projectDir] = state;
        return Result<Unit>.Ok(default);
    }

    public Result<Unit> Delete(string projectDir)
    {
        _states.Remove(projectDir);
        return Result<Unit>.Ok(default);
    }

    public string StateDirectory(string projectDir) => Path.Combine(projectDir, ".och");
}
