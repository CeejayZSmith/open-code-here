using OpenCodeHere.Core.Abstractions;
using OpenCodeHere.Core.Config;
using OpenCodeHere.Core.OpenCode;
using OpenCodeHere.Core.Projects;
using OpenCodeHere.Core.Results;
using OpenCodeHere.Core.Templates;

namespace OpenCodeHere.Tests;

internal sealed class FakeProjectStore : IProjectStore
{
    public Project Project { get; set; } = new("/project", new ProjectConfig { ProjectId = "abc" });

    public bool Initialized { get; set; } = true;

    public int InitCount { get; private set; }

    public string? SavedTemplate { get; private set; }

    public int SaveCount { get; private set; }

    public bool Exists(string projectDirectory) => Initialized;

    public Result<Project> Init(string projectDirectory)
    {
        InitCount++;
        Initialized = true;
        return Result<Project>.Ok(Project);
    }

    public Result<Project> Open(string projectDirectory) =>
        Initialized ? Result<Project>.Ok(Project) : Failure.NotInitialized(projectDirectory);

    public Result<bool> SaveTemplate(Project project, string? templateName)
    {
        SaveCount++;
        SavedTemplate = templateName;
        Project = project with { Config = project.Config with { Template = templateName } };
        return Result<bool>.Ok(true);
    }

    public IReadOnlyList<string>? SavedAdditionalDirectories { get; private set; }

    public Result<bool> SaveAdditionalDirectories(Project project, IReadOnlyList<string> directories)
    {
        SavedAdditionalDirectories = directories;
        Project = project with { Config = project.Config with { AdditionalDirectories = directories } };
        return Result<bool>.Ok(true);
    }
}

internal sealed class FakeConfigStore : IOpenCodeHereConfigStore
{
    public SecretInputs Result { get; set; } = new(null, null, null);

    public bool LastAllowShell { get; private set; }

    /// <summary>The template's <c>opencode.json</c> passed to the last <see cref="Ensure"/>.</summary>
    public string? TemplateConfig { get; private set; }

    public SecretInputs Ensure(bool allowShell, string? templateConfig)
    {
        LastAllowShell = allowShell;
        TemplateConfig = templateConfig;
        return Result;
    }
}

internal sealed class FakeRuntime : IContainerRuntime
{
    public OpenCodeRun? Ran { get; private set; }

    public int ExitCode { get; set; }

    public int RemoveCount { get; private set; }

    public Result<bool> OwnershipResult { get; set; } = Result<bool>.Ok(true);

    public IReadOnlyList<string> Describe(OpenCodeRun run) => ["docker", "run", "image", "arg with space"];

    public Task<Result<bool>> EnsureVolumeOwnedAsync(OpenCodeRun run, CancellationToken cancellationToken) =>
        Task.FromResult(OwnershipResult);

    public Task<int> RunInteractiveAsync(OpenCodeRun run, CancellationToken cancellationToken)
    {
        Ran = run;
        return Task.FromResult(ExitCode);
    }

    public Task<Result<bool>> RemoveContainerAsync(OpenCodeRun run, CancellationToken cancellationToken)
    {
        RemoveCount++;
        return Task.FromResult(Result<bool>.Ok(true));
    }

    public int RemoveVolumeCount { get; private set; }

    public List<string> Executed { get; } = [];

    public Task<Result<bool>> RemoveVolumeAsync(OpenCodeRun run, CancellationToken cancellationToken)
    {
        RemoveVolumeCount++;
        return Task.FromResult(Result<bool>.Ok(true));
    }

    public Task<int> ExecAsync(OpenCodeRun run, IReadOnlyList<string> command, CancellationToken cancellationToken)
    {
        Executed.AddRange(command);
        return Task.FromResult(ExitCode);
    }
}
internal sealed class FakeTemplates : ITemplateStore
{
    public Dictionary<string, Template> Templates { get; } = new(StringComparer.Ordinal);

    public IReadOnlyList<string> Available => Templates.Keys.ToList();

    public Template? Find(string name) => Templates.GetValueOrDefault(name);

    public HashSet<string> Shadowed { get; } = new(StringComparer.Ordinal);

    public bool ShadowsBuiltIn(string name) => Shadowed.Contains(name);

    public HashSet<string> BuiltIns { get; } = new(StringComparer.Ordinal);

    public bool IsBuiltIn(string name) => BuiltIns.Contains(name);

    public string? CopiedTo { get; private set; }

    public bool CopyFails { get; set; }

    public Result<string> CopyToUser(string name)
    {
        if (CopyFails)
        {
            return Result<string>.Fail(Failure.Usage($"'{name}' cannot be copied"));
        }

        CopiedTo = $"/user/templates/{name}";
        return Result<string>.Ok(CopiedTo);
    }

    public Template? Project { get; set; }

    public bool ProjectLookupFails { get; set; }

    public Result<Template?> FindProject(string projectDirectory) =>
        ProjectLookupFails
            ? Result<Template?>.Fail(Failure.Usage("project template has secrets"))
            : Result<Template?>.Ok(Project);

    public string? CopiedToProject { get; private set; }

    public bool CopyToProjectFails { get; set; }

    public Result<string> CopyToProject(string name, string projectDirectory)
    {
        if (CopyToProjectFails)
        {
            return Result<string>.Fail(Failure.Usage($"'{name}' cannot be copied to the project"));
        }

        CopiedToProject = $"{projectDirectory}/och-template";
        Project = new Template(
            Template.ProjectName, CopiedToProject, $"/templates/{name}/Dockerfile", null, null,
            EnvFile: null, AgentsFile: null, Kind: TemplateKind.Project);
        return Result<string>.Ok(CopiedToProject);
    }

    public void Add(string name, string? dockerfile = null, string? opencodeConfig = null, string? keys = null, string? env = null, bool allowShell = false) =>
        Templates[name] = new Template(name, $"/templates/{name}", dockerfile, opencodeConfig, keys, env, AllowShell: allowShell);

    public void AddProject(string? dockerfile = null, string? opencodeConfig = null, string? agents = null, string? shmSize = null) =>
        Project = new Template(
            Template.ProjectName, "/project/och-template", dockerfile, opencodeConfig, null,
            EnvFile: null, AgentsFile: agents, ShmSize: shmSize, Kind: TemplateKind.Project);
}

internal sealed class FakeImageBuilder : ITemplateImageBuilder
{
    public List<string> Calls { get; } = [];

    public Task<Result<string?>> EnsureImageAsync(Template templateToBuild, CancellationToken cancellationToken)
    {
        Calls.Add(templateToBuild.Name);
        return Task.FromResult(templateToBuild.Dockerfile is null
            ? Result<string?>.Ok(null)
            : Result<string?>.Ok(templateToBuild.ImageTag));
    }
}

internal sealed class FakeConfirmation : IUserConfirmation
{
    public bool? Answer { get; set; } = true;

    public string? Asked { get; private set; }

    public Result<bool> Confirm(string question)
    {
        Asked = question;
        return Answer is null
            ? Failure.Usage("not interactive")
            : Result<bool>.Ok(Answer.Value);
    }
}

internal sealed class FakeFileSystem : IFileSystem
{
    public HashSet<string> Files { get; } = new(StringComparer.Ordinal);

    public HashSet<string> Directories { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, UnixFileMode> Modes { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> Contents { get; } = new(StringComparer.Ordinal);

    public bool FileExists(string path) => Files.Contains(path);

    public bool DirectoryExists(string path) => Directories.Contains(path);

    public void CreateDirectory(string path, UnixFileMode mode)
    {
        Directories.Add(path);
        Modes[path] = mode;
    }

    public string ReadAllText(string path) => Contents[path];

    public void WriteAllText(string path, string contents)
    {
        Files.Add(path);
        Contents[path] = contents;
    }

    public void SetUnixFileMode(string path, UnixFileMode mode) => Modes[path] = mode;

    public IEnumerable<string> EnumerateFiles(string path)
    {
        var prefix = path.TrimEnd('/') + "/";
        return Files.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).ToList();
    }
}

internal sealed class FakeEnvironment : IEnvironment
{
    public string CurrentDirectory { get; set; } = "/project";

    public Dictionary<string, string> Variables { get; } = new(StringComparer.Ordinal);

    public int Uid => 1000;

    public int Gid => 1000;

    public string? GetVariable(string name) => Variables.GetValueOrDefault(name);
}
