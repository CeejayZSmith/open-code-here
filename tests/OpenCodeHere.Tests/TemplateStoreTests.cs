using OpenCodeHere.Application.IO;
using OpenCodeHere.Core.Templates;

namespace OpenCodeHere.Tests;

public sealed class TemplateStoreTests
{
    private const string BuiltIn = "/data/och/templates";
    private const string User = "/config/och/templates";

    private static (JsonTemplateStore Store, FakeFileSystem Files) Create()
    {
        var files = new FakeFileSystem();
        var environment = new FakeEnvironment { CurrentDirectory = "/project" };
        environment.Variables["XDG_DATA_HOME"] = "/data";
        environment.Variables["XDG_CONFIG_HOME"] = "/config";
        environment.Variables["HOME"] = "/home/me";
        var paths = new OchPaths(environment);
        return (new JsonTemplateStore(paths, files), files);
    }

    private static void AddTemplate(FakeFileSystem files, string root, string name)
    {
        files.Directories.Add($"{root}/{name}");
        files.Files.Add($"{root}/{name}/template.json");
        files.Contents[$"{root}/{name}/template.json"] = "{ \"name\": \"" + name + "\" }";
    }

    [Fact]
    public void Find_UserTemplate_ShadowsBuiltInOfSameName()
    {
        var (store, files) = Create();
        AddTemplate(files, BuiltIn, "dotnet");
        AddTemplate(files, User, "dotnet");
        files.Files.Add($"{User}/dotnet/Dockerfile");
        files.Contents[$"{User}/dotnet/Dockerfile"] = "USER";

        var template = store.Find("dotnet");

        Assert.NotNull(template);
        Assert.Equal($"{User}/dotnet", template!.Directory);
        Assert.Equal($"{User}/dotnet/Dockerfile", template.Dockerfile);
    }

    [Fact]
    public void Find_ParsesAllowShellFromManifest()
    {
        var (store, files) = Create();
        files.Directories.Add($"{User}/dotnet");
        files.Files.Add($"{User}/dotnet/template.json");
        files.Contents[$"{User}/dotnet/template.json"] = "{ \"allowShell\": true }";

        Assert.True(store.Find("dotnet")!.AllowShell);
    }

    [Fact]
    public void Find_AllowShellDefaultsToFalse()
    {
        var (store, files) = Create();
        AddTemplate(files, User, "plain");

        Assert.False(store.Find("plain")!.AllowShell);
    }

    [Fact]
    public void ShadowsBuiltIn_TrueOnlyWhenBothRootsHaveTheTemplate()
    {
        var (store, files) = Create();
        AddTemplate(files, BuiltIn, "dotnet");
        AddTemplate(files, User, "dotnet");
        AddTemplate(files, User, "mine");

        Assert.True(store.ShadowsBuiltIn("dotnet"));
        Assert.False(store.ShadowsBuiltIn("mine"));
    }

    [Fact]
    public void CopyToUser_CopiesEveryFileAndScriptMode()
    {
        var (store, files) = Create();
        AddTemplate(files, BuiltIn, "dotnet");
        files.Files.Add($"{BuiltIn}/dotnet/Dockerfile");
        files.Contents[$"{BuiltIn}/dotnet/Dockerfile"] = "FROM base";
        files.Files.Add($"{BuiltIn}/dotnet/run.sh");
        files.Contents[$"{BuiltIn}/dotnet/run.sh"] = "#!/bin/sh";

        var result = store.CopyToUser("dotnet");

        Assert.True(result.IsSuccess);
        Assert.Equal($"{User}/dotnet", result.Value);
        Assert.Equal("FROM base", files.Contents[$"{User}/dotnet/Dockerfile"]);
        Assert.Equal("#!/bin/sh", files.Contents[$"{User}/dotnet/run.sh"]);
        Assert.True(files.Modes[$"{User}/dotnet/run.sh"] is var mode && (mode & UnixFileMode.UserExecute) != 0);
        Assert.True(store.ShadowsBuiltIn("dotnet"));
    }

    [Fact]
    public void CopyToUser_NotBuiltIn_IsUsageFailure()
    {
        var (store, files) = Create();
        AddTemplate(files, User, "mine");

        var result = store.CopyToUser("mine");

        Assert.False(result.IsSuccess);
        Assert.Contains("not a built-in", result.Failure!.Value.Message);
    }

    [Fact]
    public void CopyToUser_ExistingUserTemplate_IsUsageFailure()
    {
        var (store, files) = Create();
        AddTemplate(files, BuiltIn, "dotnet");
        AddTemplate(files, User, "dotnet");

        var result = store.CopyToUser("dotnet");

        Assert.False(result.IsSuccess);
        Assert.Contains("already exists", result.Failure!.Value.Message);
    }

    [Fact]
    public void Find_BuiltInTemplate_UsedWhenNoUserOverride()
    {
        var (store, files) = Create();
        AddTemplate(files, BuiltIn, "dotnet");

        var template = store.Find("dotnet");

        Assert.Equal($"{BuiltIn}/dotnet", template!.Directory);
        Assert.Equal(TemplateKind.BuiltIn, template.Kind);
        Assert.False(store.ShadowsBuiltIn("dotnet"));
    }

    [Fact]
    public void Find_UserTemplate_IsTaggedUser()
    {
        var (store, files) = Create();
        AddTemplate(files, BuiltIn, "dotnet");
        AddTemplate(files, User, "dotnet");

        Assert.Equal(TemplateKind.User, store.Find("dotnet")!.Kind);
    }

    private const string Project = "/project";
    private const string ProjectTemplate = "/project/och-template";

    private static void AddProjectTemplate(FakeFileSystem files)
    {
        files.Directories.Add(ProjectTemplate);
        files.Files.Add($"{ProjectTemplate}/template.json");
        files.Contents[$"{ProjectTemplate}/template.json"] = "{ \"shmSize\": \"1g\" }";
    }

    [Fact]
    public void FindProject_Absent_IsNull()
    {
        var (store, _) = Create();

        var result = store.FindProject(Project);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
    }

    [Fact]
    public void FindProject_Present_IsTaggedProjectWithDefaults()
    {
        var (store, files) = Create();
        AddProjectTemplate(files);
        files.Files.Add($"{ProjectTemplate}/Dockerfile");
        files.Contents[$"{ProjectTemplate}/Dockerfile"] = "FROM base";
        files.Files.Add($"{ProjectTemplate}/AGENTS.md");
        files.Contents[$"{ProjectTemplate}/AGENTS.md"] = "# agents";

        var template = store.FindProject(Project).Value!;

        Assert.Equal(Template.ProjectName, template.Name);
        Assert.Equal(TemplateKind.Project, template.Kind);
        Assert.Equal($"{ProjectTemplate}/Dockerfile", template.Dockerfile);
        Assert.Equal($"{ProjectTemplate}/AGENTS.md", template.AgentsFile);
        Assert.Equal("1g", template.ShmSize);
        Assert.Null(template.EnvFile);
        Assert.Null(template.KeysDirectory);
    }

    [Fact]
    public void FindProject_WithKeysDirectory_Fails()
    {
        var (store, files) = Create();
        AddProjectTemplate(files);
        files.Directories.Add($"{ProjectTemplate}/keys");

        var result = store.FindProject(Project);

        Assert.False(result.IsSuccess);
        Assert.Contains("keys/", result.Failure!.Value.Message);
        Assert.Contains("not allowed", result.Failure!.Value.Message);
    }

    [Fact]
    public void FindProject_WithDotEnv_Fails()
    {
        var (store, files) = Create();
        AddProjectTemplate(files);
        files.Files.Add($"{ProjectTemplate}/.env");
        files.Contents[$"{ProjectTemplate}/.env"] = "SECRET=x";

        var result = store.FindProject(Project);

        Assert.False(result.IsSuccess);
        Assert.Contains(".env", result.Failure!.Value.Message);
    }

    [Fact]
    public void FindProject_WithSecretsEnv_Fails()
    {
        var (store, files) = Create();
        AddProjectTemplate(files);
        files.Files.Add($"{ProjectTemplate}/secrets.env");
        files.Contents[$"{ProjectTemplate}/secrets.env"] = "SECRET=x";

        var result = store.FindProject(Project);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void FindProject_EnvExampleIsAllowed()
    {
        var (store, files) = Create();
        AddProjectTemplate(files);
        files.Files.Add($"{ProjectTemplate}/env.example");
        files.Contents[$"{ProjectTemplate}/env.example"] = "UNITY_SERIAL=";

        Assert.True(store.FindProject(Project).IsSuccess);
    }

    [Fact]
    public void FindProject_MissingManifest_Fails()
    {
        var (store, files) = Create();
        files.Directories.Add(ProjectTemplate);

        var result = store.FindProject(Project);

        Assert.False(result.IsSuccess);
        Assert.Contains("template.json", result.Failure!.Value.Message);
    }

    [Fact]
    public void CopyToProject_CopiesIntoOchTemplate()
    {
        var (store, files) = Create();
        AddTemplate(files, BuiltIn, "dotnet");
        files.Files.Add($"{BuiltIn}/dotnet/Dockerfile");
        files.Contents[$"{BuiltIn}/dotnet/Dockerfile"] = "FROM base";

        var result = store.CopyToProject("dotnet", Project);

        Assert.True(result.IsSuccess);
        Assert.Equal(ProjectTemplate, result.Value);
        Assert.Equal("FROM base", files.Contents[$"{ProjectTemplate}/Dockerfile"]);
    }

    [Fact]
    public void CopyToProject_ExistingProjectTemplate_Fails()
    {
        var (store, files) = Create();
        AddTemplate(files, BuiltIn, "dotnet");
        AddProjectTemplate(files);

        var result = store.CopyToProject("dotnet", Project);

        Assert.False(result.IsSuccess);
        Assert.Contains("already defines", result.Failure!.Value.Message);
    }
}
