using System.Text.Json;
using OpenCodeHere.Core.OpenCode;

namespace OpenCodeHere.Tests;

public sealed class BaselinePolicyTests
{
    private static JsonElement Parse(bool allowShell) =>
        JsonDocument.Parse(BaselinePolicy.Json(allowShell)).RootElement;

    private static IEnumerable<(string Action, string Resource, string Effect)> Rules(bool allowShell) =>
        Parse(allowShell).GetProperty("permissions").EnumerateArray()
            .Select(r => (
                r.GetProperty("action").GetString()!,
                r.GetProperty("resource").GetString()!,
                r.GetProperty("effect").GetString()!));

    [Fact]
    public void AdditionalDirectoriesAreReadOnlyAndNeverEditable()
    {
        var rules = Rules(allowShell: false);

        Assert.Contains(("external_directory", "/additional/*", "allow"), rules);
        Assert.Contains(("read", "/additional/*", "allow"), rules);
        Assert.Contains(("edit", "/additional/*", "deny"), rules);
    }

    [Fact]
    public void ExternalAccessAsksByDefault()
    {
        Assert.Contains(("external_directory", "*", "ask"), Rules(allowShell: false));
    }

    [Theory]
    [InlineData(false, "ask")]
    [InlineData(true, "allow")]
    public void ShellEffectFollowsTheTemplate(bool allowShell, string expected)
    {
        Assert.Contains(("shell", "*", expected), Rules(allowShell));
    }

    [Fact]
    public void BaselineIsValidJson()
    {
        Assert.Equal(JsonValueKind.Object, Parse(allowShell: true).ValueKind);
    }
}
