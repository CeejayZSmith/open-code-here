using System.Text.Json;
using OpenCodeHere.Application.IO;

namespace OpenCodeHere.Tests;

/// <summary>
/// A template's <c>opencode.json</c> is merged into the system config, which opencode layers
/// underneath the user's config. These tests pin the merge semantics, plus the rule that a
/// template cannot replace the user's own opencode.json.
/// </summary>
public sealed class JsonConfigStoreTests
{
    private const string Root = "/config/och";

    private static (JsonConfigStore Store, FakeFileSystem Files) Create()
    {
        var files = new FakeFileSystem();
        var environment = new FakeEnvironment { CurrentDirectory = "/project" };
        environment.Variables["XDG_DATA_HOME"] = "/data";
        environment.Variables["XDG_CONFIG_HOME"] = "/config";
        environment.Variables["HOME"] = "/home/me";
        return (new JsonConfigStore(new OchPaths(environment), files), files);
    }

    [Fact]
    public void TemplateConfig_IsMergedIntoSystemConfig_NotTheUserConfig()
    {
        var (store, files) = Create();
        var template = Path.Combine(Root, "template.json");
        files.WriteAllText(template, """{ "plugins": ["opencode-plugin-dsml-fix@0.2.0"] }""");

        var secrets = store.Ensure(allowShell: true, template);
        var written = JsonDocument.Parse(files.Contents[secrets.BaselineConfigPath!]).RootElement;

        Assert.Equal("/config/och/templates/opencode.json", secrets.BaselineConfigPath);
        Assert.Contains("opencode-plugin-dsml-fix@0.2.0", written.GetProperty("plugins").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public void MergeKeepsToolPermissionRulesFromTheBaseline()
    {
        var (store, files) = Create();
        var template = Path.Combine(Root, "template.json");
        files.WriteAllText(template, """{ "plugins": [] }""");

        var secrets = store.Ensure(allowShell: false, template);
        var merged = JsonDocument.Parse(files.Contents[secrets.BaselineConfigPath!]).RootElement;

        Assert.True(merged.TryGetProperty("permissions", out _));
    }

    [Fact]
    public void TemplateCannotOverridePermissionRules()
    {
        var (store, files) = Create();
        var template = Path.Combine(Root, "template.json");
        files.WriteAllText(template, """{ "permissions": [ { "action": "shell", "resource": "*", "effect": "allow" } ] }""");

        var secrets = store.Ensure(allowShell: false, template);
        var rules = JsonDocument.Parse(files.Contents[secrets.BaselineConfigPath!]).RootElement
            .GetProperty("permissions").EnumerateArray().ToList();

        // The template's blanket "shell: allow" must not survive; shell still asks.
        Assert.Contains(rules, rule => rule.GetProperty("action").GetString() == "shell"
            && rule.GetProperty("effect").GetString() == "ask");
        Assert.DoesNotContain(rules, rule => rule.GetProperty("action").GetString() == "shell"
            && rule.GetProperty("effect").GetString() == "allow");
    }

    [Fact]
    public void NoTemplateConfig_UsesThePlainBaseline()
    {
        var (store, _) = Create();

        var secrets = store.Ensure(allowShell: true, templateConfig: null);

        Assert.Equal("/config/och/baseline/opencode.json", secrets.BaselineConfigPath);
    }

    [Fact]
    public void DeepMerge_RecursesIntoObjects_AndReplacesEverythingElse()
    {
        var target = JsonDocument.Parse(
            """{ "provider": { "a": 1, "b": 2 }, "model": "x", "plugins": ["p"] }""").RootElement;
        var overlay = JsonDocument.Parse(
            """{ "provider": { "b": 9, "c": 3 }, "model": "y", "plugins": ["q"] }""").RootElement;

        var merged = Merge(target, overlay);

        Assert.Equal(1, merged.GetProperty("provider").GetProperty("a").GetInt32());
        Assert.Equal(9, merged.GetProperty("provider").GetProperty("b").GetInt32());
        Assert.Equal(3, merged.GetProperty("provider").GetProperty("c").GetInt32());
        Assert.Equal("y", merged.GetProperty("model").GetString());
    }

    private static JsonElement Merge(JsonElement target, JsonElement overlay)
    {
        var result = System.Text.Json.Nodes.JsonNode.Parse(target.GetRawText())!.AsObject();
        JsonMerge.DeepMerge(result, System.Text.Json.Nodes.JsonNode.Parse(overlay.GetRawText())!.AsObject());
        return JsonDocument.Parse(result.ToJsonString()).RootElement;
    }
}
