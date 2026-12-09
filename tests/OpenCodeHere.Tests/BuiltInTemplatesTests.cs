using OpenCodeHere.Application.IO;

namespace OpenCodeHere.Tests;

/// <summary>
/// Built-in templates ship inside the binary, so a binary upgrade must reach an existing install.
/// Replacing the binary (rather than running <c>install.sh</c>, which clears the directory) used to
/// leave stale templates behind forever — including a template's <c>opencode.json</c>.
/// </summary>
public sealed class BuiltInTemplatesTests
{
    private static (OchPaths Paths, FakeFileSystem Files) Create()
    {
        var files = new FakeFileSystem();
        var environment = new FakeEnvironment { CurrentDirectory = "/project" };
        environment.Variables["XDG_DATA_HOME"] = "/data";
        environment.Variables["XDG_CONFIG_HOME"] = "/config";
        environment.Variables["HOME"] = "/home/me";
        return (new OchPaths(environment), files);
    }

    [Fact]
    public void Install_ExtractsEmbeddedTemplates_WhenDataDirectoryIsMissing()
    {
        var (paths, files) = Create();

        BuiltInTemplates.Install(paths, files);

        Assert.True(files.FileExists($"{paths.Templates}/unity/template.json"));
        Assert.True(files.FileExists($"{paths.Templates}/unity/opencode.json"));
        Assert.Contains("opencode-plugin-dsml-recover", files.Contents[$"{paths.Templates}/unity/opencode.json"]);
    }

    [Fact]
    public void Install_ExtractsThePythonTemplate_WithItsShellConveniences()
    {
        var (paths, files) = Create();

        BuiltInTemplates.Install(paths, files);

        Assert.Equal(
            """
            {
              "name": "python",
              "description": "opencode with Python 3.14, uv and common Python dev tooling, for Python projects.",
              "allowShell": true
            }

            """,
            files.Contents[$"{paths.Templates}/python/template.json"].Replace("\r\n", "\n"));
        Assert.Contains("apk add", files.Contents[$"{paths.Templates}/python/Dockerfile"]);
        Assert.Contains("uv", files.Contents[$"{paths.Templates}/python/Dockerfile"]);
        Assert.True(files.FileExists($"{paths.Templates}/python/AGENTS.md"));
    }

    [Fact]
    public void Install_OffersThePythonEnvExample()
    {
        var (paths, files) = Create();

        BuiltInTemplates.Install(paths, files);

        var env = $"{paths.UserTemplates}/python/.env";
        Assert.True(files.FileExists(env));
        Assert.Contains("UV_SYSTEM_CERTS=1", files.Contents[env]);

        // The user's own .env is never overwritten, even if the example changes.
        files.Contents[env] = "UV_SYSTEM_CERTS=0";
        BuiltInTemplates.Install(paths, files);
        Assert.Equal("UV_SYSTEM_CERTS=0", files.Contents[env]);
    }

    [Fact]
    public void Install_RefreshesStaleEmbeddedTemplateFiles()
    {
        var (paths, files) = Create();
        BuiltInTemplates.Install(paths, files);

        // Simulate an older binary: the template config on disk predates the current one.
        var config = $"{paths.Templates}/unity/opencode.json";
        files.Contents[config] = "{ \"plugins\": [\"opencode-plugin-dsml-fix@0.2.0\"] }";

        BuiltInTemplates.Install(paths, files);

        Assert.Contains("opencode-plugin-dsml-recover", files.Contents[config]);
    }

    [Fact]
    public void Install_AddsTemplateFilesNewToThisBinary()
    {
        var (paths, files) = Create();
        BuiltInTemplates.Install(paths, files);

        // Simulate an install that predates the template's opencode.json entirely.
        var config = $"{paths.Templates}/dotnet/opencode.json";
        files.Files.Remove(config);
        files.Contents.Remove(config);

        BuiltInTemplates.Install(paths, files);

        Assert.True(files.FileExists(config));
    }

    [Fact]
    public void Install_IsIdempotent_ForCurrentTemplates()
    {
        var (paths, files) = Create();
        BuiltInTemplates.Install(paths, files);
        var before = new Dictionary<string, string>(files.Contents, StringComparer.Ordinal);

        BuiltInTemplates.Install(paths, files);

        Assert.Equal(before, files.Contents);
    }

    [Fact]
    public void Install_NeverTouchesUserTemplates()
    {
        var (paths, files) = Create();
        var userConfig = $"{paths.UserTemplates}/unity/opencode.json";
        files.WriteAllText(userConfig, "user-edited");

        BuiltInTemplates.Install(paths, files);

        Assert.Equal("user-edited", files.Contents[userConfig]);
    }
}
