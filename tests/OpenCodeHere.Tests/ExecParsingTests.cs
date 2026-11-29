using OpenCodeHere.CLI;

namespace OpenCodeHere.Tests;

public sealed class ExecParsingTests
{
    private static CommandBuilder Exec(List<string> received) =>
        CommandBuilder.Create("exec", "Run a command")
            .WithOption("project-directory", "project directory")
            .WithArgument("command")
            .WithHandler((parsed, _) =>
            {
                received.AddRange(parsed.Rest);
                return ValueTask.FromResult(CLIApplication.Success);
            });

    private static async Task<(int Code, List<string> Command)> Run(params string[] args)
    {
        var received = new List<string>();
        var writer = new TestCLIWriter();
        var app = CLIApplication.Create("och", "test").Add(Exec(received));
        var code = await app.RunAsync(args, new CommandContext(writer, writer, CancellationToken.None));
        return (code, received);
    }

    [Fact]
    public async Task EverythingAfterDoubleDash_IsPassedThroughVerbatim()
    {
        var (code, command) = await Run("exec", "--project-directory", "/p", "--", "unity", "auth", "login", "--insecure-storage");

        Assert.Equal(0, code);
        Assert.Equal(["unity", "auth", "login", "--insecure-storage"], command);
    }

    [Fact]
    public async Task DoubleDash_KeepsFlagsThatLookLikeOurs()
    {
        var (_, command) = await Run("exec", "--", "unity", "license", "activate", "--serial", "F4-1", "--non-interactive");

        Assert.Equal(["unity", "license", "activate", "--serial", "F4-1", "--non-interactive"], command);
    }

    [Fact]
    public async Task WithoutDoubleDash_NoCommandIsCaptured()
    {
        var (_, command) = await Run("exec", "--project-directory", "/p");

        Assert.Empty(command);
    }
}
