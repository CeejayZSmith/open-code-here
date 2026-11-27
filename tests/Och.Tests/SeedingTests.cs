using Och.Infrastructure.Io;
using Och.Infrastructure.Seeding;
using Och.Tests.Fakes;

namespace Och.Tests;

public sealed class SeedingTests
{
    private static EmbeddedResourceSeeder MakeSeeder(FakeFileSystem fs) =>
        new(fs, typeof(Och.Cli.ExitCodes).Assembly);

    [Fact]
    public void Embedded_ContainsFullAndUnityTemplates()
    {
        var fs = new FakeFileSystem();
        var names = MakeSeeder(fs).ReadEmbedded().Select(x => x.Path).ToList();

        Assert.Contains("templates/full/template.json", names);
        Assert.Contains("templates/unity/template.json", names);
        Assert.Contains("templates/unity/Dockerfile", names);
        Assert.Contains("secrets.example.env", names);
    }

    [Fact]
    public void Seed_CreatesMissingFiles()
    {
        var fs = new FakeFileSystem();
        var report = MakeSeeder(fs).Seed(fs.ConfigDirectory);

        Assert.Contains(Path.Combine(fs.ConfigDirectory, "templates", "full", "template.json"), report.Created);
        Assert.Empty(report.Skipped);
    }

    [Fact]
    public void Seed_OverwritesBuiltInTemplates()
    {
        var fs = new FakeFileSystem();
        var seeder = MakeSeeder(fs);
        seeder.Seed(fs.ConfigDirectory);

        // Simulate a stale/edited built-in template, then seed again.
        var target = Path.Combine(fs.ConfigDirectory, "templates", "full", "template.json");
        fs.WriteAllText(target, "{\"stale\":true}");

        var report = seeder.Seed(fs.ConfigDirectory);
        Assert.Contains(target, report.Created);
        Assert.NotEqual("{\"stale\":true}", fs.ReadAllText(target));
    }

    [Fact]
    public void Seed_DoesNotOverwriteSecretsExample()
    {
        var fs = new FakeFileSystem();
        var seeder = MakeSeeder(fs);
        seeder.Seed(fs.ConfigDirectory);

        var secrets = Path.Combine(fs.ConfigDirectory, "secrets.example.env");
        fs.WriteAllText(secrets, "# user edit\n");

        var report = seeder.Seed(fs.ConfigDirectory);
        Assert.Contains(secrets, report.Skipped);
        Assert.Equal("# user edit\n", fs.ReadAllText(secrets));
    }

    [Fact]
    public void Seed_SecondRunIsQuietWhenUnchanged()
    {
        var fs = new FakeFileSystem();
        var seeder = MakeSeeder(fs);
        seeder.Seed(fs.ConfigDirectory);

        var report = seeder.Seed(fs.ConfigDirectory);
        Assert.Empty(report.Created);
    }

    [Fact]
    public void SeedDefaults_SeedsTemplatesAndKeysDir()
    {
        var fs = new FakeFileSystem();
        var store = new JsonConfigStore(fs, seeder: MakeSeeder(fs));

        var result = store.SeedDefaults();

        Assert.True(result.IsSuccess);
        Assert.True(fs.FileExists(store.OpenCodeConfigPath));
        Assert.True(fs.FileExists(Path.Combine(store.TemplatesDirectory, "full", "template.json")));
        Assert.True(fs.DirectoryExists(store.KeysDirectory));
    }

    [Fact]
    public void SeededTemplate_LoadsBack()
    {
        var fs = new FakeFileSystem();
        var store = new JsonConfigStore(fs, seeder: MakeSeeder(fs));
        store.SeedDefaults();

        var template = store.LoadTemplate("full");
        Assert.True(template.IsSuccess);
        Assert.Equal("full", template.Value.Name);
        Assert.False(string.IsNullOrEmpty(template.Value.Image.Base));
    }
}
