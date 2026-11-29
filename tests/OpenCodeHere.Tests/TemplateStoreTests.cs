using OpenCodeHere.Application.IO;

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
        Assert.False(store.ShadowsBuiltIn("dotnet"));
    }
}
