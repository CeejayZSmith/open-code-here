using System.Reflection;
using System.Text.Json;

namespace OpenCodeHere.Tests;

/// <summary>
/// Every built-in template ships an <c>opencode.json</c> so the container's global opencode
/// config asks for the DSML recovery plugin. A provider that leaks DeepSeek tool calls as
/// text (see opencode#50206, #49050, #55378) otherwise ends turns that look finished but
/// never ran their tools, and the session sits idle until someone types "continue".
/// </summary>
public sealed class BuiltInTemplatePluginTests
{
    private const string ResourcePrefix = "templates/";
    private const string Package = "opencode-plugin-dsml-recover@1.2.0";

    private static Assembly Application => typeof(BuiltInTemplatePluginTests).Assembly
        .GetReferencedAssemblies()
        .Select(Assembly.Load)
        .Single(assembly => assembly.GetName().Name == "och");

    private static List<string> Templates() =>
        Application.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                && name.EndsWith("/template.json", StringComparison.Ordinal))
            .Select(name => name[ResourcePrefix.Length..^"/template.json".Length])
            .ToList();

    private static Dictionary<string, JsonElement> ConfigsByTemplate()
    {
        var configs = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        foreach (var template in Templates())
        {
            using var stream = Application.GetManifestResourceStream($"{ResourcePrefix}{template}/opencode.json");
            if (stream is null)
            {
                continue;
            }

            var config = JsonDocument.Parse(new StreamReader(stream).ReadToEnd()).RootElement;
            configs[template] = config.Clone();
        }

        return configs;
    }

    [Fact]
    public void EveryBuiltInTemplate_EnablesTheDsmlPlugin()
    {
        var templates = Templates();

        Assert.NotEmpty(templates);

        var configs = ConfigsByTemplate();

        foreach (var template in templates)
        {
            Assert.True(configs.ContainsKey(template), $"built-in template '{template}' has no opencode.json");
            Assert.Equal(Package, Plugins(configs[template]).Select(plugin => plugin.GetProperty("package").GetString()).Single());
        }
    }

    [Fact]
    public void ConfigsAreValidJsonWithTheSchema()
    {
        foreach (var (_, config) in ConfigsByTemplate())
        {
            Assert.Equal(JsonValueKind.Object, config.ValueKind);
            Assert.Equal("https://opencode.ai/config.json", config.GetProperty("$schema").GetString());
        }
    }

    [Fact]
    public void PluginCoversDeepSeekLeakingProviders()
    {
        foreach (var (template, config) in ConfigsByTemplate())
        {
            var providers = Plugins(config).Single().GetProperty("options").GetProperty("providers")
                .EnumerateArray().Select(provider => provider.GetString()).ToList();

            Assert.True(providers.Contains("opencode-go"), $"'{template}' does not enable the plugin for opencode-go");
            Assert.True(providers.Contains("deepinfra"), $"'{template}' does not enable the plugin for deepinfra");
        }
    }

    private static List<JsonElement> Plugins(JsonElement config) =>
        config.GetProperty("plugins").EnumerateArray().ToList();
}
