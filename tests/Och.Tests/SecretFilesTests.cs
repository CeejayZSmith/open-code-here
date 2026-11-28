using Och.Application.Models;
using Och.Application.Services;
using Och.Application.Templates;
using Och.Tests.Fakes;

namespace Och.Tests;

/// <summary>Secret-looking files in shared trees are reported, never silently exposed.</summary>
public sealed class SecretFilesTests
{
    [Theory]
    [InlineData("/p/.env", true)]
    [InlineData("/p/.env.local", true)]
    [InlineData("/p/staging.env", true)]
    [InlineData("/p/deploy.pem", true)]
    [InlineData("/p/server.key", true)]
    [InlineData("/p/README.md", false)]
    [InlineData("/p/ProjectVersion.txt", false)]
    [InlineData("/p/main.cs", false)]
    public void ClassifiesFiles(string path, bool secret) =>
        Assert.Equal(secret, SecretFiles.IsSecret(path));

    [Fact]
    public async Task Pipeline_ReportsSecretsInSharedTrees()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        fs.AddFile("/proj/.env", "TOKEN=1");
        fs.AddFile("/proj/certs/dev.pem", "");
        fs.AddDirectory("/proj/certs");

        var progress = new List<string>();
        var pipe = new RunPipeline(new FakeContainerRuntime(), new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));
        var template = new Template
        {
            Name = "full",
            Image = new TemplateImage { Base = "img:1" },
            Mounts = [new TemplateMount { Source = "${PROJECT}", Target = "/workspace/main" }],
        };

        var outcome = await pipe.ExecuteAsync(template, null, Options(), allowPull: false, onProgress: progress.Add);

        Assert.True(outcome.IsSuccess);
        Assert.Contains(progress, p => p.Contains("warning") && p.Contains(".env"));
    }

    [Fact]
    public async Task GitIgnore_ForLayoutTemplates_AlsoExcludesSecrets()
    {
        var fs = new FakeFileSystem();
        fs.AddDirectory("/proj");
        var template = new Template
        {
            Name = "unity",
            Image = new TemplateImage { Base = "img:1" },
            Project = new ProjectLayout { ManageGitIgnore = true, Private = [new ProjectPrivateVolume { Path = "Library" }] },
        };
        var pipe = new RunPipeline(new FakeContainerRuntime(), new FakeImageRegistry(), fs, new RunProject(fs, new StubConfigStore(fs)));

        await pipe.ExecuteAsync(template, null, Options(), allowPull: false);

        var text = fs.ReadAllText("/proj/.gitignore");
        Assert.Contains("/Library", text);
        Assert.Contains(".env", text);
        Assert.Contains("*.pem", text);
    }

    [Fact]
    public void ExternalsResolve_UniqueTargetsForSameFolderName()
    {
        var externals = Externals.Resolve(["/a/shared", "/b/shared"]);

        Assert.Equal("/workspace/external/shared", externals[0].Target);
        Assert.Equal("/workspace/external/shared-2", externals[1].Target);
        Assert.All(externals, e => Assert.True(e.Readonly));
    }

    private static RunOptions Options() => new()
    {
        ProjectDir = "/proj",
        TemplateName = "full",
        Uid = 1000,
        Gid = 1000,
    };
}
